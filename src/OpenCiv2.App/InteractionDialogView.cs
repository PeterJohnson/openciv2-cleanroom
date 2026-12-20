using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenCiv2.Base;
using OpenCiv2.Console;
using OpenCiv2.Contracts;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

namespace OpenCiv2.App;

/// <summary>Nonblocking P04 dialog with custom drawn, accessible button hit regions.</summary>
internal sealed partial class InteractionDialogView : UserControl
{
    private readonly SessionPanel session;
    private readonly RuleIconSource? icons;
    private readonly InteractionDialogModel model = new();
    private readonly TextBlock title = new()
    {
        FontFamily = DesktopTheme.Display,
        FontSize = 20,
        FontWeight = FontWeight.Bold,
        Foreground = DesktopTheme.Gold,
        Background = DesktopTheme.Ink,
        Padding = new(10, 5),
        TextTrimming = TextTrimming.CharacterEllipsis
    };
    private readonly Viewbox settlement = new() { IsVisible = false, MaxHeight = 145 };
    internal Func<int, string?>? CalendarDate { get; init; }
    private void ShowSettlement(InteractionSpec spec, Control fallback)
    {
        settlement.Child = null;
        settlement.IsVisible = false;
        var capture = CaptureDisplay.Read(spec);
        var display = FoundingDisplay.Read(spec);
        if (session.View.SinglePlayer is not { } play ||
            (capture?.Observer ?? display?.Observer) != play.Observation.Observer)
        {
            return;
        }

        var canvas = new Canvas { Width = 1170, Height = 455, ClipToBounds = true };
        canvas.Children.Add(new CityPanorama.Landscape(capture is null && spec.CityReport is null ? 0 : 1) { Width = 1170, Height = 455 });
        var art = new RuleIconControl { Width = 342, Height = 250 };
        if (capture != null)
        {
            var city = fallback is Map.MapControl { Scene: { } observed } ? capture.Appearance(observed.Map) : null;
            art.Show(city is { } known ? icons?.City(known) : icons?.City(0), capture.Name);
            title.Text = $"City captured  ·  {capture.Name}";
        }
        else if (spec.CityReport is { } report && report.Owner == display?.Observer)
        {
            if (fallback is Map.MapControl { Scene: { } scene } && scene.Contains(report.Position) &&
                scene.Objects(report.Position).City?.Details?.Appearance.Value is { } appearance)
            {
                art.Show(icons?.City(appearance), report.Name);
            }

            title.Text = $"{report.Name} founded  ·  {CalendarDate?.Invoke(play.Year) ?? play.Year.ToString()}";
        }
        else if (display?.Settler is { } worker)
        {
            art.Show(icons?.Unit(worker.Type.Value), worker.Name);
            title.Text = $"Build a city  ·  {worker.Name} ({worker.Position.X}, {worker.Position.Y})";
        }
        else
        {
            return;
        }

        Canvas.SetLeft(art, 414);
        Canvas.SetTop(art, 132);
        canvas.Children.Add(art);
        settlement.Child = canvas;
        settlement.IsVisible = true;
    }

    private readonly ScrollViewer scroll = new();
    private bool throneAward;
    private readonly StackPanel visitActions = new();
    private readonly ContentControl discovery = new() { IsVisible = false };
    private ulong previousNotice;
    private readonly StackPanel choices = new() { Spacing = 8 };
    private readonly Border scores = new() { IsVisible = false };
    private readonly Border conquest = new() { IsVisible = false };
    private readonly Viewbox finale = new() { IsVisible = false, MaxHeight = 172 };
    private readonly ScrollViewer endingCaption = new() { IsVisible = false, MaxHeight = 100, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
    private readonly TextBlock prompt = new() { TextWrapping = TextWrapping.Wrap, FontSize = 17 };
    private readonly TextBlock target = new() { TextWrapping = TextWrapping.Wrap, FontSize = 13 };
    private readonly Dictionary<int, DialogChoiceButton> buttons = [];
    private readonly Border card;
    private readonly StackPanel body;
    private readonly PowerHistoryView history = new();
    private readonly CityReportView city = new();
    private readonly CouncilVideoView video;
    private readonly Border vessel = new() { IsVisible = false };
    internal ShipArtwork? ShipArt { get; init; }
    internal SpaceshipDisplay? Ship => (vessel.Child as SpaceshipView)?.Display;
    private readonly Border bench = new() { IsVisible = false };
    private readonly HeraldVideoView herald;
    private readonly EndingVideoView ending;
    private readonly LaunchVideoView launch;
    private readonly Func<DialogIdentity, LaunchMovieMedia?>? launchContent;
    private readonly Func<DialogIdentity, EndingMovieMedia?>? endingContent;
    private readonly Func<DialogIdentity, HeraldMovieMedia?>? heraldContent;
    private readonly Func<DialogIdentity, CouncilPreview?>? preview;
    private readonly Func<DialogIdentity, ThronePresentation?>? throneContent;
    private readonly Func<DialogIdentity, CouncilPresentation?>? council;
    private readonly Expander? console;
    private readonly TextBox? replyInput;
    private readonly TextBox textInput = new() { IsVisible = false, IsUndoEnabled = false };
    private readonly TextBlock textLabel = new() { IsVisible = false };
    private Control? returnFocus;
    private DialogIdentity? displayed;
    public DialogView? Model => model.View;
    internal CouncilBench? Council => bench.Child as CouncilBench;
    internal bool ShowingSettlement => settlement.IsVisible && IsVisible;
    internal string Caption => title.Text ?? "";
    internal string VisiblePrompt => prompt.IsVisible ? prompt.Text ?? "" : "";
    public string Prompt => Model?.Spec.Prompt ?? prompt.Text ?? "";
    public string Target => target.Text ?? "";
    internal bool PlayingMedia => video.Playing || herald.Playing || ending.Playing || launch.Playing;
    internal Dictionary<int, Button> ProductHelp { get; } = [];
    internal Expander? BlockedProducts { get; private set; }
    public IReadOnlyDictionary<int, DialogChoiceButton> Choices => buttons;
    public TextBox? ReplyInput => replyInput;
    public TextBox TextEditor => textInput;
    public Button Cancel { get; private set; } = new() { Content = "Cancel command", IsEnabled = false };
    public event Action? Responded;
    public event Action<DialogIdentity, EncyclopediaSubject>? ReferenceRequested;
    public Button? Reference { get; private set; }

    public InteractionDialogView(SessionPanel session, bool pinnedFonts, bool consoleReplies = false, RuleIconSource? icons = null,
        Func<DialogIdentity, CouncilPresentation?>? council = null, IPresentationVideo? videoPlayer = null,
        Func<DialogIdentity, HeraldMovieMedia?>? heraldContent = null,
        Func<DialogIdentity, EndingMovieMedia?>? endingContent = null,
        Func<DialogIdentity, LaunchMovieMedia?>? launchContent = null,
        Func<DialogIdentity, ThronePresentation?>? throneContent = null, Func<DialogIdentity, CouncilPreview?>? preview = null)
    {
        this.session = session;
        this.icons = icons;
        this.council = council;
        this.preview = preview;
        this.throneContent = throneContent;
        this.heraldContent = heraldContent;
        this.endingContent = endingContent;
        this.launchContent = launchContent;
        launch = new(videoPlayer, SeamApp.AudioDecoder);
        ending = new(videoPlayer, SeamApp.AudioDecoder);
        herald = new(videoPlayer, SeamApp.AudioDecoder);
        video = new(videoPlayer) { IsVisible = false };
        video.ChapterStarted += page => (bench.Child as CouncilBench)?.Playing(page);
        IsVisible = false;
        AutomationProperties.SetAutomationId(this, "interaction-dialog");
        AutomationProperties.SetName(this, "Command decision");
        AutomationProperties.SetAutomationId(Cancel, "dialog.cancel");

        if (pinnedFonts)
        {
            title.FontFamily = GraphicsFonts.Serif;
        }

        AutomationProperties.SetAutomationId(textInput, "dialog.text");
        textInput.KeyUp += (_, args) =>
        {
            if (args.Key == Key.Enter && args.KeyModifiers == KeyModifiers.None && displayed is { } identity
                && model.View?.Spec.TextInput is { } field)
            { Respond(identity, field.SubmitChoice); args.Handled = true; }
        };
        body = new StackPanel { Spacing = 8, Children = { finale, conquest, scores, endingCaption, discovery, settlement, prompt, history, city, vessel, bench, video, herald, ending, launch, target, textLabel, textInput, choices, Cancel } };
        if (consoleReplies)
        {
            var entry = replyInput = new() { PlaceholderText = "reply <choice> or cancel", IsUndoEnabled = false };
            AutomationProperties.SetAutomationId(entry, "dialog.console");
            entry.KeyUp += (_, args) =>
            {
                if (args.Key != Key.Enter || displayed is not { } identity)
                {
                    return;
                }

                try
                {
                    var choice = CommandText.Decision(entry.Text ?? "");
                    Respond(identity, choice);
                }
                catch (ArgumentException error)
                {
                    target.Text = error.Message;
                }

                args.Handled = true;
            };
            body.Children.Add(console = new Expander { Header = "Command console", Content = entry });
        }
        DockPanel.SetDock(visitActions, Dock.Bottom);
        scroll.Content = body;
        DockPanel.SetDock(title, Dock.Top);
        card = new Border
        {
            Padding = new Thickness(12),
            Margin = new Thickness(16),
            MaxWidth = 470,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Background = Brush.Parse("#fff8e7"),
            BorderBrush = Brush.Parse("#a58557"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Child = new DockPanel { Children = { title, visitActions, scroll } }
        };
        KeyboardNavigation.SetTabNavigation(card, KeyboardNavigationMode.Cycle);
        Content = new Border { Background = Brush.Parse("#b0172b33"), Child = card };
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
    }

    public void RememberFocus(Control fallback)
    {
        returnFocus = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is Control current &&
            current is not MenuItem ? current : fallback;
    }

    internal void RestoreFocus(bool returningFromHelp = false)
    {
        if (IsVisible && IsEffectivelyEnabled && (returningFromHelp || !IsKeyboardFocusWithin) && Model?.Submitted == false)
        {
            (initialReply ?? (textInput.IsVisible ? textInput : (throneAward || scores.IsVisible || vessel.IsVisible || ResearchDisplay.Read(Model?.Spec) != null ? buttons.Values.First() : buttons.GetValueOrDefault(1)) ?? buttons.Values.FirstOrDefault() as Control ?? Cancel)).Focus();
        }
    }

    internal void StopMovies() { herald.Show(null, null); ending.Show(null, null); launch.Show(null, null); }

    internal void Conceal(Control fallback)
    {
        returnFocus = null;
        Refresh(fallback);
    }

    internal void RefreshArt()
    {
        foreach (var image in body.GetVisualDescendants().OfType<RuleIllustrationView>())
        { image.Refresh(); }
    }

    public void Refresh(Control fallback)
    {
        var prior = previousNotice;
        previousNotice = session.View.Notices?.Items.LastOrDefault()?.Sequence ?? 0;
        model.Refresh(session.View);
        var view = model.View;
        bool wasVisible = IsVisible;
        IsVisible = view is not null;
        if (view is null)
        {
            discovery.Content = null;
            discovery.IsVisible = false;
            video.Show(null, null);
            herald.Show(null, null);
            ending.Show(null, null);
            launch.Show(null, null);
            if (Reference is not null)
            { body.Children.Remove(Reference); Reference = null; }
            scores.Child = null;
            scores.IsVisible = false;
            conquest.Child = null;
            conquest.IsVisible = false;
            finale.Child = null;
            finale.IsVisible = false;
            vessel.Child = null;
            vessel.IsVisible = false;
            bench.Child = null;
            bench.IsVisible = false;
            throneAward = false;
            displayed = null;
            ClearForeign();
            endingCaption.Content = null;
            endingCaption.IsVisible = false;
            title.Text = prompt.Text = target.Text = "";
            history.Show(null);
            settlement.Child = null;
            settlement.IsVisible = false;
            city.Show(null);
            textInput.Text = "";
            textLabel.Text = "";
            AutomationProperties.SetName(textInput, "Text reply");
            replyInput?.Clear();
            if (console is not null)
            { console.IsExpanded = false; }
            textInput.IsVisible = textLabel.IsVisible = false;
            foreach (var button in buttons.Values)
            {
                button.IsEnabled = false;
            }
            choices.Children.Clear();
            buttons.Clear();
            ProductHelp.Clear();
            BlockedProducts = null;
            Cancel.IsEnabled = false;
            if ((wasVisible || returnFocus is not null) && fallback.IsEffectivelyEnabled)
            {
                var restore = returnFocus is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } saved
                    ? saved : fallback;
                restore.Focus();
                returnFocus = null;
            }
            return;
        }

        var advice = view.Submitted ? null : council?.Invoke(view.Identity);
        bool tutorial = EncyclopediaSubject.FromTarget(view.Spec.Target) is { Kind: EncyclopediaSubjectKind.Unit or EncyclopediaSubjectKind.Improvement }
            && view.Spec.Choices is [0] && view.Spec.Options is [{ Value: 0, Illustration: not null, Detail.Length: > 0 }];
        var scenario = ScenarioDisplay.Read(view.Spec);
        if (console is not null)
        { console.IsVisible = !tutorial && scenario is null; }
        bool opening = displayed != view.Identity;
        if (opening)
        {
            var identity = view.Identity;
            if (Reference is not null)
            { body.Children.Remove(Reference); Reference = null; }
            if (ReferenceRequested is not null && EncyclopediaSubject.FromTarget(view.Spec.Target) is { } subject)
            {
                Reference = tutorial
                    ? new DialogChoiceButton("Open in Civilopedia…", "", icons, view.Spec.Options[0].Illustration)
                    : new Button { Content = "Open in Civilopedia…", HorizontalAlignment = HorizontalAlignment.Left };
                AutomationProperties.SetAutomationId(Reference, "dialog.encyclopedia");
                Reference.Click += (_, _) => ReferenceRequested?.Invoke(identity, subject);
                body.Children.Insert(tutorial ? body.Children.IndexOf(prompt) + 1 : 1, Reference);
            }
            displayed = view.Identity;
            scroll.Offset = default;
            var ownedCity = view.Spec.Target is CommandValue.City cityTarget
                ? session.View.Cities?.Records.FirstOrDefault(c => c.Slot == cityTarget.Value.Slot && c.Token == cityTarget.Value.Token) : null;
            card.MinWidth = FoundingDisplay.Read(view.Spec) is not null ? 405 : view.Spec.UnitLayout == UnitChoiceLayout.Destination ? 410 : view.Spec.Prompt.Length > 180 ? 360 : 0;
            card.MaxWidth = view.Spec.UnitLayout == UnitChoiceLayout.Stack ? 610 : 470;
            title.Text = view.Spec.UnitLayout == UnitChoiceLayout.Destination ? "Go to city" : view.Spec.UnitLayout == UnitChoiceLayout.Stack ? "Select from stack" : ownedCity is null ? "Your decision" : $"{ownedCity.Name}  ·  Size {ownedCity.Size}  ·  {ProductionDisplay.Shields(ownedCity.ShieldBox)}";
            if (tutorial)
            {
                title.Text = "Tutorial  ·  " + view.Spec.Options[0].Detail;
            }
            ClearForeign();
            prompt.Padding = scenario is null ? default : new Thickness(14, 12);
            prompt.Background = scenario is null ? null : DesktopTheme.Cream;
            prompt.Foreground = scenario is null ? Brushes.Black : DesktopTheme.Ink;
            if (scenario is not null)
            {
                card.MinWidth = 424;
                card.MaxWidth = 590;
                title.Text = scenario.Title;
            }
            var caravan = CaravanDisplay.Read(view.Spec);
            var government = GovernmentDisplay.Read(view.Spec);
            discovery.Content = null;
            if (previousNotice > prior && session.View.Notices is { } news)
            {
                foreach (var item in news.Items.Reverse().TakeWhile(n => n.Sequence > prior))
                {
                    if (AdvanceDisplay.Read(item) is { } displayInfo)
                    {
                        discovery.Content = new AdvanceCard(icons, displayInfo, item, () => RestoreFocus(true));
                        break;
                    }
                }
            }
            discovery.IsVisible = discovery.Content is not null;
            var rates = RateDisplay.Read(view.Spec);
            title.Foreground = rates?.Draft.LimitWarning == true ? Brush.Parse("#FF9880") : DesktopTheme.Gold;
            var mission = MissionDisplay.Read(view.Spec);
            var audience = AudienceDisplay.Read(view.Spec);
            var foreign = ForeignDisplay.Read(view.Spec);
            var research = ResearchDisplay.Read(view.Spec);
            if (research is not null)
            {
                title.Text = research.Title;
                card.MinWidth = card.MaxWidth = research.IsChooser ? 664 : 490;
            }
            var cargo = TradeDisplay.Read(view.Spec);
            if (cargo is not null)
            {
                title.Text = cargo.Title;
                if (cargo.Goods)
                {
                    card.MinWidth = card.MaxWidth = 680;
                }

                if (cargo.Intro is not null)
                {
                    card.MinWidth = 460;
                }

                if (cargo.Paired)
                {
                    card.MinWidth = card.MaxWidth = 550;
                }
            }
            if (view.Spec.CityReport is { } visit)
            {
                card.MinWidth = card.MaxWidth = 640;
                string cityLabel = string.IsNullOrWhiteSpace(visit.Name) ? $"Tile {visit.Position.X}, {visit.Position.Y}" : visit.Name;
                title.Text = $"{cityLabel}  ·  Size {visit.Size}  ·  City report";
                body.Children.Remove(choices);
                if (choices.Parent is null)
                {
                    visitActions.Children.Add(choices);
                }
            }
            else if (visitActions.Children.Remove(choices))
            {
                body.Children.Insert(body.Children.IndexOf(Cancel), choices);
            }
            // The fixed P09 envelope is part of pending native saves. Leave authored text intact.
            var award = view.Spec.Prompt.StartsWith("Throne room\n", StringComparison.Ordinal) &&
                view.Spec.Target is CommandValue.Integer actor && actor.Value == identity.Client.Observer.Value &&
                view.Spec.Choices.Count > 1 && view.Spec.Choices.Last() == -1 &&
                view.Spec.Choices.SkipLast(1).All(id => id is >= 0 and <= 7 or >= 100 and <= 106)
                ? throneContent?.Invoke(identity) : null;
            throneAward = award is not null;
            if (throneAward)
            {
                card.MaxWidth = 930;
                card.MinWidth = 710;
                title.Text = "An honor for your reign  ·  Choose an improvement";
            }
            bool meeting = advice is not null || view.Spec.Prompt.StartsWith("High Council\nMilitary: ", StringComparison.Ordinal) &&
                view.Spec.Choices.Count == 1 && view.Spec.Choices[0] == 0;
            bench.Child = null;
            bench.IsVisible = meeting;
            var display = ShipArt is null ? null : SpaceshipDisplay.Read(view.Spec);
            vessel.Child = display is null ? null : new SpaceshipView(display, ShipArt!, icons);
            vessel.IsVisible = display is not null;
            prompt.IsVisible = !meeting && display is null;
            if (display is not null)
            {
                card.MinWidth = 724;
                card.MaxWidth = 900;
                title.Text = display.Title;
            }
            else if (view.Spec.SpaceshipLaunch is { } launchOwner)
            {
                title.Text = launchOwner == view.Identity.Client.Observer ? "Launch requested" : "Rival spaceship launched";
            }

            if (meeting)
            {
                card.MinWidth = 720;
                card.MaxWidth = 920;
                title.Text = view.Spec.Prompt.Split('\n')[0];
            }
            conquest.Child = null;
            conquest.IsVisible = false;
            finale.Child = null;
            finale.IsVisible = false;
            endingCaption.IsVisible = false;
            endingCaption.Content = null;
            if (view.Spec.Ending is { } outcome)
            {
                title.Text = outcome switch
                {
                    EndingKind.Defeat => "The fall of an empire",
                    EndingKind.Conquest => "World conquest",
                    EndingKind.CompetingArrival => "A rival reaches Alpha Centauri",
                    _ => "Arrival at Alpha Centauri"
                };
                card.MinWidth = 678;
                card.MaxWidth = 760;
                finale.Child = outcome is EndingKind.Arrival or EndingKind.CompetingArrival
                    && icons?.Artwork("resource/ss.dll/gifs/498") is { } still
                    ? RuleIconControl.Picture(still, title.Text!, 640, 240) : new EndingScene(outcome) { Width = 640, Height = 172 };
                if (EndingDisplay.Read(view.Spec)?.Conquests is { Count: > 0 } entries)
                {
                    conquest.Child = new ConquestRoll(entries, icons);
                    conquest.IsVisible = true;
                }
                scroll.Offset = default;
            }
            scores.Child = null;
            scores.IsVisible = false;
            if (ScoreDisplay.Read(view.Spec) is { } report)
            {
                title.Text = report.Heading;
                card.MinWidth = 610;
                card.MaxWidth = 700;
                prompt.IsVisible = false;
                scores.Child = new ScoreView(report, icons);
                scores.IsVisible = true;
            }
            if (view.Spec.PowerHistory is not null)
            {
                title.Text = "Power history";
                card.MinWidth = 680;
                card.MaxWidth = 850;
            }
            var assembly = SpaceshipPartMeter.Read(view.Spec);
            if (assembly is not null)
            {
                title.Text = "Spaceship assembly";
                card.MinWidth = 440;
            }
            replyInput?.Clear();
            textInput.IsVisible = textLabel.IsVisible = view.Spec.TextInput is not null;
            ShowSettlement(view.Spec, fallback);
            textInput.Text = view.Spec.TextInput?.InitialText ?? "";
            textInput.PlaceholderText = null;
            if (settlement.IsVisible && view.Spec.TextInput is { } nameField)
            {
                textInput.PlaceholderText = $"Enter a name (up to {nameField.MaximumLength} characters)";
                textInput.SelectAll();
            }
            textLabel.Text = view.Spec.TextInput?.Label ?? "";
            AutomationProperties.SetName(textInput, view.Spec.TextInput?.Label ?? "Text reply");
            choices.Children.Clear();
            buttons.Clear();
            ProductHelp.Clear();
            BlockedProducts = null;
            var production = ProductionDisplay.Read(view.Spec);
            if (production is not null)
            {
                title.Text = production.Title;
                card.MaxWidth = 650;
                if (production.Current is not null)
                {
                    card.MinWidth = 550;
                    if (production.Restrictions.Count > 0)
                    {
                        BlockedProducts = new Expander
                        {
                            Header = $"Unavailable here ({production.Restrictions.Count})",
                            Content = new TextBlock { Text = string.Join("\n", production.Restrictions), TextWrapping = TextWrapping.Wrap, MaxWidth = 500 }
                        };
                        AutomationProperties.SetAutomationId(BlockedProducts, "production.restrictions");
                        choices.Children.Add(BlockedProducts);
                    }
                }
            }
            // Capture this interaction's identity in every handler, including cancellation.
            IEnumerable<int> ordered = view.Spec.Options.Count == 0
                ? view.Spec.Choices.OrderBy(value => value == 1 ? 0 : 1) : view.Spec.Choices;
            Grid? goods = null;
            int goodCount = 0;
            foreach (int value in ordered)
            {
                if (production?.Current is not null && ProductionDisplay.FreeChoice(value))
                { continue; }
                RuleIllustration? illustration = null;
                string label = value switch { 1 => "Confirm", 0 => "Decline", _ => $"Choice {value}" };
                string detail = value switch
                {
                    1 => "Continue with this command",
                    0 => "Leave the stack unchanged",
                    _ => "Use this offered choice"
                };
                if (view.Spec.Options.FirstOrDefault(option => option.Value == value) is { } option)
                {
                    label = option.Label;
                    detail = tutorial ? "" : option.Detail;
                    illustration = tutorial && Reference is not null ? null : option.Illustration;
                }
                else if (!view.Spec.Cancellable && session.View.Play?.Research.FirstOrDefault(a => a.Id == value) is { } advance)
                {
                    label = advance.Name;
                    detail = $"Research choice {value}";
                }
                else if (value == 0 && view.Spec.Target is null)
                {
                    detail = "Keep playing the current turn";
                }

                if (mission?.Price is int price && value > 0)
                {
                    detail = $"{price * value} gold";
                }
                if (audience is { Menu: true } && value is 3 or 4)
                {
                    detail = "This request can end the audience.";
                }
                if (AirliftDisplay.Read(view.Spec) is { } flight)
                {
                    if (flight.Destination is not null)
                    {
                        detail = value == 0 ? "Keep the unit here." : "Risk losing the unit in flight.";
                        if (value == 1)
                        {
                            illustration = new(RuleIllustrationKind.Unit, flight.UnitType);
                        }
                    }
                    else if (flight.Airports.FirstOrDefault(a => a.Id == value) is { } airport)
                    {
                        detail = $"Tile {airport.Position.X}, {airport.Position.Y}  ·  " + (airport.Used ? "Already used this turn" : "Available");
                        illustration = AirliftDisplay.AirportIcon;
                    }
                }
                if (LandingDisplay.Read(view.Spec) is { } landing && value == 1)
                {
                    illustration = new(RuleIllustrationKind.Unit, landing.UnitType);
                    detail = landing.Passenger;
                }
                if (PillageDisplay.Read(view.Spec) is { } pillage)
                {
                    detail = value < 0 ? "Keep all improvements." : pillage.Details[value];
                }
                bool wake = view.Spec.UnitLayout == UnitChoiceLayout.Stack && value >= 9;
                var button = wake ? new DialogChoiceButton("Wake", "") : new DialogChoiceButton(label, detail, icons, illustration, compact: caravan is not null || government is not null || rates is not null || foreign is not null || audience is not null || mission is not null);
                if (wake)
                {
                    AutomationProperties.SetName(button, label);
                }

                AutomationProperties.SetAutomationId(button, $"dialog.choice.{value}");
                button.Click += (_, _) => Respond(identity, value);
                buttons.Add(value, button);
                if (meeting && view.Spec.Choices.Count == 6 && value != 5)
                {
                    // The portrait owns this exact reply button.
                    continue;
                }
                if (caravan is not null || government is not null || rates is not null || mission is not null || audience is not null || foreign is not null || research is not null)
                {
                    continue;
                }

                if (cargo is { Goods: true } && value >= 0)
                {
                    if (goodCount % 3 == 0)
                    {
                        goods = new Grid { ColumnDefinitions = new("*,*,*"), ColumnSpacing = 6 };
                        choices.Children.Add(goods);
                    }
                    Grid.SetColumn(button, goodCount++ % 3);
                    goods!.Children.Add(button);
                }
                else if (cargo is { Paired: true })
                {
                    // C07 reserves 0–3 for loads and 4–7 for their matching reports.
                    if (value < 4)
                    {
                        continue;
                    }

                    var pair = new Grid { ColumnDefinitions = new("*,*"), ColumnSpacing = 8 };
                    pair.Children.Add(buttons[value - 4]);
                    Grid.SetColumn(button, 1);
                    pair.Children.Add(button);
                    choices.Children.Add(pair);
                }
                else if (assembly is not null)
                {
                    choices.Children.Add(SpaceshipView.PartRow(assembly[value], button));
                }
                else if (award is not null)
                {
                    if (value == -1)
                    {
                        choices.Children.Add(ThroneView.Award(award, buttons, icons));
                        choices.Children.Add(button);
                    }
                }
                else if (production?.Current is not null)
                {
                    int gift = value + ProductionDisplay.FreeOffset;
                    bool grant = view.Spec.Choices.Contains(gift);
                    var row = new Grid { ColumnDefinitions = new(grant ? "*,Auto,Auto" : "*,Auto"), ColumnSpacing = 5 };
                    if (grant)
                    {
                        var free = new DialogChoiceButton("Free item", "", compact: true) { VerticalAlignment = VerticalAlignment.Center };
                        AutomationProperties.SetName(free, "Free item · " + label);
                        AutomationProperties.SetAutomationId(free, $"dialog.choice.{gift}");
                        free.Click += (_, _) => Respond(identity, gift);
                        buttons.Add(gift, free);
                        Grid.SetColumn(free, 2);
                        row.Children.Add(free);
                    }
                    var help = new Button { Content = "Help", VerticalAlignment = VerticalAlignment.Center };
                    AutomationProperties.SetName(help, "Help for " + label);
                    AutomationProperties.SetAutomationId(help, "production.help." + value);
                    help.Click += (_, _) =>
                    {
                        if (Model is not { Submitted: false } current || current.Identity != identity || !ReferenceEquals(ProductHelp.GetValueOrDefault(value), help))
                        {
                            return;
                        }

                        initialReply = button;
                        ReferenceRequested?.Invoke(identity, ProductionDisplay.Subject(value));
                    };
                    ProductHelp[value] = help;
                    row.Children.Add(button);
                    Grid.SetColumn(help, 1);
                    row.Children.Add(help);
                    choices.Children.Add(row);
                }
                else if (view.Spec.UnitLayout != UnitChoiceLayout.Stack || value < 0)
                {
                    choices.Children.Add(button);
                }
                else if (wake)
                {
                    var row = new Grid { ColumnDefinitions = new("*,94"), ColumnSpacing = 6 };
                    row.Children.Add(buttons[value - 9]);
                    Grid.SetColumn(button, 1);
                    row.Children.Add(button);
                    choices.Children.Add(row);
                }
            }
            if (caravan is not null)
            {
                title.Text = "Caravan arrival";
                card.MinWidth = card.MaxWidth = 500;
                var route = new DockPanel();
                if (icons is not null)
                {
                    var image = new RuleIllustrationView(icons, new(RuleIllustrationKind.Unit, caravan.Unit), caravan.Cargo) { Margin = new(0, 0, 12, 0) };
                    DockPanel.SetDock(image, Dock.Left);
                    route.Children.Add(image);
                }
                var label = new StackPanel();
                label.Children.Add(new TextBlock
                {
                    Text = $"{caravan.Origin}  →  {caravan.Destination}",
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = DesktopTheme.Gold,
                    FontSize = 18,
                    FontWeight = FontWeight.Bold
                });
                string demand = caravan.Demanded switch { true => "In demand", false => "No demand", null => "Food shipment" };
                label.Children.Add(new TextBlock
                {
                    Text = $"{caravan.Cargo}   ·   {demand}",
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = DesktopTheme.Cream,
                    FontSize = 15
                });
                route.Children.Add(label);
                choices.Children.Add(new Border { Background = DesktopTheme.Ink, Padding = new(12, 8), Child = route });
                foreach (var action in buttons.Values)
                {
                    choices.Children.Add(action);
                }

                initialReply = buttons[0];
            }
            else if (government is not null)
            {
                ShowGovernment(government, view.Spec);
            }
            else if (rates is not null)
            {
                ShowRates(rates, view.Spec.Prompt);
            }
            else if (research is not null)
            {
                ShowResearch(research);
            }
            else if (foreign is not null)
            {
                ShowForeign(identity, foreign, view.Spec.Prompt);
            }
            else if (audience is not null)
            {
                ShowAudience(identity, audience, view.Spec.Prompt);
            }
            else if (mission is not null)
            {
                ShowMission(mission, view.Spec.Prompt);
            }

            if (display is not null)
            {
                choices.Children.Clear();
                var row = new Grid { ColumnDefinitions = new("*,*"), ColumnSpacing = 10, Margin = new(0, 0, 8, 0) };
                foreach (var (id, button) in buttons)
                {
                    Grid.SetColumn(button, id);
                    row.Children.Add(button);
                }
                choices.Children.Add(row);
            }
            if (meeting)
            {
                bench.Child = new CouncilBench(advice, view.Spec.Prompt, buttons, preview?.Invoke(view.Identity), content =>
                {
                    if (displayed != identity)
                    {
                        return;
                    }

                    title.Text = ReferenceEquals(content, advice) ? view.Spec.Prompt.Split('\n')[0] : "High Council — Preview";
                    video.Show(identity, content);
                });
            }

            Cancel.IsEnabled = false;
            body.Children.Remove(Cancel);
            Cancel = new Button { Content = research is not null ? "Back" : cargo is not null ? "Return to cargo" : "Cancel command", HorizontalAlignment = HorizontalAlignment.Left };
            AutomationProperties.SetAutomationId(Cancel, "dialog.cancel");
            Cancel.Click += (_, _) => Respond(identity, null);
            if (console is null)
            { body.Children.Add(Cancel); }
            else
            {
                // Replacing a decision must keep tools after every player action.
                console.IsExpanded = false;
                body.Children.Insert(body.Children.IndexOf(console), Cancel);
            }
            if (mission is not null && mission.SeparateCancel && view.Spec.Cancellable)
            {
                Cancel.Content = "Cancel";
                initialReply = Cancel;
            }
        }

        prompt.Text = view.Spec.PowerHistory is not null && view.Spec.Prompt.StartsWith("Power history\n", StringComparison.Ordinal)
            ? view.Spec.Prompt["Power history\n".Length..] : EndingDisplay.Read(view.Spec)?.Caption ?? TradeDisplay.Read(view.Spec)?.Intro ?? view.Spec.Prompt;
        if (AirliftDisplay.Read(view.Spec) is { } airRoute)
        {
            bool warning = airRoute.Destination is not null;
            title.Text = warning ? "Airlift at risk" : "Airlift";
            prompt.Text = airRoute.Origin + (warning ? $" to {airRoute.Destination}" : "") + "\n" + prompt.Text +
                (warning ? "" : "\nBoth airports will be used for this turn.");
            initialReply = buttons.GetValueOrDefault(warning ? 0 : -1);
        }
        if (PalaceDisplay.Read(view.Spec) is { } palace)
        {
            title.Text = $"{palace.Adjective} capital threatened";
            prompt.Text = $"{view.Spec.Prompt}\nTreasury: {palace.Gold} gold before capture.";
            if (opening)
            { initialReply = buttons.GetValueOrDefault(0); }
        }
        if (opening && ProductionDisplay.Read(view.Spec) is { } product)
        {
            initialReply = product.Current is { } item ? buttons.GetValueOrDefault(item) ?? buttons.Values.FirstOrDefault() : buttons.GetValueOrDefault(0);
        }
        if (MovementQuestionDisplay.Read(view.Spec) is { } movement)
        {
            title.Text = movement.Fatigue ? "Reduced attack strength" : "Long move";
            prompt.Text = movement.Actor + "\n" + prompt.Text;
            initialReply = buttons.GetValueOrDefault(1);
        }
        if (AttackDisplay.Read(view.Spec) is { } hostility)
        {
            title.Text = hostility.SpecialTarget is { } tile ? $"Nuclear attack · Tile {tile.X}, {tile.Y}" : "Hostile action";
            prompt.Text = $"{hostility.Counterpart} · {hostility.Treaty}\n{prompt.Text}";
            if (hostility.SpecialTarget is not null)
            {
                prompt.Text += "\nProceeding risks nuclear devastation around the target.";
            }

            initialReply = buttons.GetValueOrDefault(0);
        }
        if (ExpulsionDisplay.Read(view.Spec) is { } incident)
        {
            title.Text = "Border encounter";
            prompt.Text = $"{incident.Territory} · {incident.Treaty}\n{prompt.Text}\n\nExpel sends the visitor home. Reaching the treaty warning costs movement, even if you cancel there.";
            initialReply = buttons.GetValueOrDefault(0);
        }
        if (LandingDisplay.Read(view.Spec) is { } shore)
        {
            title.Text = "Landfall";
            prompt.Text += "\n" + shore.Passenger + (shore.Destination is null ? "" : $" → {shore.Destination}");
            initialReply = buttons.GetValueOrDefault(0);
        }
        if (PillageDisplay.Read(view.Spec) is { } site)
        {
            title.Text = "Pillage";
            prompt.Text += "\n" + site.Location;
            initialReply = buttons.GetValueOrDefault(-1);
        }
        if (DisbandDisplay.Read(view.Spec) is { } disband)
        {
            prompt.Text += "\n\n" + disband.Consequences;
            initialReply = buttons.GetValueOrDefault(0);
        }
        if (DepartureDisplay.Read(view.Spec) is { } departure)
        {
            prompt.Text += "\n\n" + departure.Consequences;
            initialReply = buttons.GetValueOrDefault(0);
        }
        if (view.Spec.Ending is not null)
        {
            prompt.IsVisible = false;
            if (opening)
            {
                endingCaption.Content = new TextBlock { Text = prompt.Text, TextWrapping = TextWrapping.Wrap, FontSize = 16, LineHeight = 20 };
                endingCaption.Offset = default;
                endingCaption.IsVisible = !string.IsNullOrEmpty(prompt.Text);
            }
        }

        bench.IsEnabled = !view.Submitted;
        video.Show(view.Submitted ? null : view.Identity, view.Submitted ? null : Council?.PreviewContent ?? advice);
        var movie = !view.Submitted && advice is null ? endingContent?.Invoke(view.Identity) : null;
        finale.IsVisible = finale.Child is not null && movie?.Video is null;
        ending.Show(movie is null ? null : view.Identity, movie);
        var launchMovie = !view.Submitted && advice is null && movie is null ? launchContent?.Invoke(view.Identity) : null;
        launch.Show(launchMovie is null ? null : view.Identity, launchMovie);
        bool showHerald = !view.Submitted && advice is null && movie is null && launchMovie is null;
        herald.Show(showHerald ? view.Identity : null, showHerald ? heraldContent?.Invoke(view.Identity) : null);
        history.Show(view.Spec.PowerHistory, CalendarDate);
        city.Show(view.Spec.CityReport, icons, overview: true);
        // A mission identifies a foreign target through the authorized prompt, outside our unit roster.
        target.Text = view.Submitted ? "Waiting for the command to finish…" : session.View.Message == "text_too_long"
            && view.Spec.TextInput is { } field ? $"Use at most {field.MaximumLength} characters." : MissionDisplay.Read(view.Spec) is null && MovementQuestionDisplay.Read(view.Spec) is null ? DescribeTarget(view.Spec.Target) : "";
        if (view.Spec.CityReport is not null && view.Spec.Prompt == "City: " + view.Spec.CityReport.Name)
        {
            prompt.IsVisible = false;
        }

        target.IsVisible = ProductionDisplay.Read(view.Spec) is null && view.Spec.CityReport is null && !string.IsNullOrWhiteSpace(target.Text);
        textInput.IsEnabled = !view.Submitted;
        if (Reference is not null)
        { Reference.IsEnabled = !view.Submitted; }
        foreach (var button in buttons.Values)
        {
            button.IsEnabled = !view.Submitted;
        }
        if (replyInput is not null)
        {
            replyInput.IsEnabled = !view.Submitted;
        }

        bool hasDecline = PalaceDisplay.Read(view.Spec) is not null || ProductionDisplay.Read(view.Spec) is { Current: null } || MovementQuestionDisplay.Read(view.Spec) is not null || AttackDisplay.Read(view.Spec) is not null || ExpulsionDisplay.Read(view.Spec) is not null ||
            AirliftDisplay.Read(view.Spec) is not null || LandingDisplay.Read(view.Spec) is not null ||
            PillageDisplay.Read(view.Spec) is not null || DisbandDisplay.Read(view.Spec) is not null;
        if (scenario is not null && view.Spec.TextInput is null)
        {
            // Authored timeout defaults do not select a reply on the user's behalf.
            initialReply = buttons.Values.FirstOrDefault();
        }
        Cancel.IsVisible = scenario is not { Event: true } && !tutorial && !hasDecline && MissionDisplay.Read(view.Spec) is not { SeparateCancel: false } && AudienceDisplay.Read(view.Spec) is null && ForeignDisplay.Read(view.Spec) is null && !(ResearchDisplay.Read(view.Spec) is { IsChooser: false } && buttons.Count == 1) && !(TradeDisplay.Read(view.Spec) is not null && buttons.ContainsKey(-1)) && !scores.IsVisible && !vessel.IsVisible && !throneAward && view.Spec.Cancellable && view.Spec.UnitLayout == UnitChoiceLayout.Ordinary;
        Cancel.IsEnabled = view.Spec.Cancellable && !view.Submitted;
        if (opening)
        {
            // Native keyboard dispatch can open this view before its new choices
            // are arranged. Focus after layout, without stealing focus from a
            // later interaction or a choice the user has already reached.
            var identity = view.Identity;
            Dispatcher.UIThread.Post(() =>
            {
                if (displayed == identity)
                {
                    RestoreFocus();
                }
            }, DispatcherPriority.Input);
        }
    }

    private void ShowResearch(ResearchDisplay list)
    {
        // Keep introductory guidance beside the live choice and its own Help
        // actions, including a return from one of those articles.
        if (list.IsChooser && session.View.SinglePlayer is { } play &&
            session.View.Notices?.Items.LastOrDefault(n => n.Turn == play.Turn && TutorialGuide.Read(n) is { ResearchChoice: true }) is { } notice)
        {
            var row = new DockPanel { Background = DesktopTheme.Cream };
            if (icons is not null && TutorialGuide.Read(notice)?.Illustration is { } library)
            {
                var image = new RuleIllustrationView(icons, library, "Research") { Margin = new(8, 0) };
                DockPanel.SetDock(image, Dock.Left);
                row.Children.Add(image);
            }
            row.Children.Add(new TextBlock { Text = notice.Text, Foreground = DesktopTheme.Ink, Margin = new(6), TextWrapping = TextWrapping.Wrap });
            AutomationProperties.SetAutomationId(row, "guide.research");
            choices.Children.Add(row);
        }

        if (list.Advice is { } advice)
        {
            choices.Children.Add(new Border
            {
                Background = DesktopTheme.Ink,
                Padding = new(9, 6),
                Child = new TextBlock
                {
                    Text = advice,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = DesktopTheme.Cream
                }
            });
        }
        if (!list.IsChooser)
        {
            if (list.Subjects is { Count: > 0 } advances)
            {
                var items = new WrapPanel();
                foreach (var advance in advances)
                {
                    var chip = new StackPanel { Width = 138, Margin = new(3), Background = DesktopTheme.Gold };
                    if (icons is not null && advance.Illustration is { } art)
                    {
                        chip.Children.Add(new RuleIllustrationView(icons, art, advance.Label) { HorizontalAlignment = HorizontalAlignment.Center });
                    }

                    chip.Children.Add(new TextBlock { Text = advance.Label, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new(4) });
                    items.Children.Add(chip);
                }
                choices.Children.Add(new ScrollViewer { Content = items, MaxHeight = 190 });
            }
            foreach (var button in buttons.Values)
            {
                choices.Children.Add(button);
            }

            return;
        }
        var navigation = new Grid { ColumnSpacing = 6 };
        var subjects = new StackPanel { Spacing = 4 };
        foreach (var (id, button) in buttons)
        {
            if (id is < 0 or >= 100 and < 1000)
            {
                Grid.SetColumn(button, navigation.ColumnDefinitions.Count);
                navigation.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
                navigation.Children.Add(button);
                continue;
            }
            if (id >= 1000 && buttons.ContainsKey(id - 1000))
            {
                continue;
            }

            if (buttons.TryGetValue(1000 + id, out var help))
            {
                var row = new Grid { ColumnDefinitions = new("*,*"), ColumnSpacing = 6 };
                row.Children.Add(button);
                Grid.SetColumn(help, 1);
                row.Children.Add(help);
                subjects.Children.Add(row);
            }
            else
            {
                subjects.Children.Add(button);
            }
        }
        if (navigation.Children.Count > 0)
        {
            choices.Children.Add(navigation);
        }

        var roster = new ScrollViewer { MaxHeight = 290, Content = subjects, Padding = new(0, 0, 12, 0) };
        AutomationProperties.SetName(roster, list.Title + " choices");
        choices.Children.Add(roster);
    }

    private string DescribeTarget(CommandValue? value)
    {
        if (value is CommandValue.Unit unit)
        {
            var own = session.View.Units?.Records.FirstOrDefault(
                item => item.Slot == unit.Value.Slot && item.Token == unit.Value.Token);
            return own is null ? "This unit is no longer available. The command will be checked again." :
                $"Unit {own.Slot.Value} · tile {own.Position.X}, {own.Position.Y}";
        }
        return "";
    }

    private void CancelCurrent(object? sender, RoutedEventArgs e)
    {
        if (displayed is { } identity)
        {
            Respond(identity, null);
        }
    }

    // The stock council has one Continue choice. A chapter-based council
    // has a distinct Close choice because zero selects the military advisor.
    internal int? AdvisorCloseChoice
    {
        get
        {
            if (Model is not { Submitted: false } current)
            { return null; }
            if (Council is not null)
            { return current.Spec.Choices is [0] ? 0 : current.Spec.Choices.Contains(5) ? 5 : null; }
            return ForeignDisplay.Read(current.Spec) is { Veto: false } && current.Spec.Choices.Contains(-1) ? -1 : null;
        }
    }

    internal bool CloseAdvisor()
        => AdvisorCloseChoice is { } close && Respond(Model!.Identity, close);

    private bool Respond(DialogIdentity identity, int? choice)
    {
        string? text = model.View is { } view && view.Identity == identity && view.Spec.TextInput?.SubmitChoice == choice
            ? textInput.Text ?? "" : null;
        if (model.View is { } current && current.Identity == identity && ForeignDisplay.Read(current.Spec) is { View: ForeignMinisterView.Contacts } && choice is > 0)
        {
            lastParty = (identity, choice.Value);
        }
        bool accepted = model.Respond(session, identity, choice, text);
        if (model.View is null or { Submitted: true })
        {
            video.Show(null, null);
            herald.Show(null, null);
            ending.Show(null, null);
            launch.Show(null, null);
        }

        Responded?.Invoke();
        return accepted;
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta | KeyModifiers.Alt)) != 0)
        {
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Escape)
        {
            CancelCurrent(this, e);
            e.Handled = true;
        }
    }
}

/// <summary>A custom painted choice with Button's pointer, keyboard and automation behavior.</summary>
internal sealed class DialogChoiceButton : Button
{
    protected override Type StyleKeyOverride => typeof(Button);

    public DialogChoiceButton(string label, string detail, RuleIconSource? icons = null, RuleIllustration? illustration = null, bool compact = false)
    {
        HorizontalAlignment = HorizontalAlignment.Stretch;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        AutomationProperties.SetName(this, label);
        AutomationProperties.SetHelpText(this, detail);
        Template = new FuncControlTemplate<DialogChoiceButton>((owner, _) => new ChoiceSurface(owner, label, detail, icons, illustration, compact));
    }

    private sealed class ChoiceSurface : Decorator
    {
        private readonly DialogChoiceButton owner;

        public ChoiceSurface(DialogChoiceButton owner, string label, string detail, RuleIconSource? icons, RuleIllustration? illustration, bool compact)
        {
            this.owner = owner;
            MinHeight = detail.Length == 0 ? 40 : 70;
            Child = new StackPanel
            {
                Margin = compact ? new Thickness(9, 6) : new Thickness(18, 12),
                Spacing = 3,
                Children =
                {
                    new TextBlock
                    {
                        Text = label, FontSize = compact?14:16, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap
                    },
                    new TextBlock { Text = detail, FontSize = 12, TextWrapping = TextWrapping.Wrap, IsVisible = detail.Length != 0 }
                }
            };
            if (icons is not null && illustration is not null)
            {
                var text = Child;
                Child = null;
                text.Margin = new(0);
                Grid.SetColumn(text, 1);
                Child = new Grid
                {
                    Margin = new(18, 12),
                    ColumnDefinitions = new("Auto,*"),
                    ColumnSpacing = 10,
                    Children = { new RuleIllustrationView(icons, illustration, label), text }
                };
            }
            owner.PropertyChanged += (_, _) => InvalidateVisual();
        }

        public override void Render(DrawingContext context)
        {
            var fill = Brush.Parse(!owner.IsEnabled ? "#e8e3d7" : owner.IsPressed ? "#c5d4ce" :
                owner.IsPointerOver ? "#e0ebe3" : "#f8f1df");
            var outline = new Pen(Brush.Parse(owner.IsKeyboardFocusWithin ? "#225e67" : "#b8a47e"),
                owner.IsKeyboardFocusWithin ? 3 : 1);
            context.DrawRectangle(fill, outline, new Rect(Bounds.Size).Deflate(2), 5, 5);
            base.Render(context);
        }
    }
}
