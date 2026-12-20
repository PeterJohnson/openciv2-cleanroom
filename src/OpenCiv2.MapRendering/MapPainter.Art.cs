using System.Diagnostics;
using System.Globalization;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;
using SkiaSharp;

namespace OpenCiv2.MapRendering;

public sealed partial class MapPainter
{
    private static readonly MapArtCatalog Catalog = MapArtCatalog.Stock;
    private static readonly SKColor HudBackground = new(0xd91a2427);
    private static readonly SKColor HudText = new(0xfffff0d1);
    private static readonly SKColor Unavailable = new(0xff8a8f91);
    private static readonly float[] Greyscale =
    [
        .2126f,.7152f,.0722f,0,0, .2126f,.7152f,.0722f,0,0, .2126f,.7152f,.0722f,0,0, 0,0,0,1,0
    ];

    private MapDrawStats DrawBase(SKCanvas canvas, MapScene value, FrameKey frame, List<CityLabel> labels,
        SKRectI? damage = null, TerrainFrame? terrain = null, SKSurface? raster = null, bool replayGround = false,
        bool reuseGroundAtlas = false, MapDetail? detailOverride = null)
    {
        var camera = frame.Camera;
        var detail = detailOverride ?? MapTileArt.Detail(camera.Zoom);
        long start = Stopwatch.GetTimestamp();
        SKRect? logicalDamage = damage is { } patch ? ToLogical(patch, frame.Scaling) : null;
        var replayArea = damage ?? new SKRectI(0, 0, viewportInfo.Width, viewportInfo.Height);
        bool banded = raster is not null && CanPaintForegroundBands(value, frame, replayArea);
        // Replay the ground and foreground into the same rows during large
        // first frames or a full repaint of a retained viewport. Resolve all
        // chunk misses before parallel playback begins.
        using var groundRecorder = banded && replayGround && terrain is null ? new SKPictureRecorder() : null;
        if (terrain is null && groundRecorder is null)
        {
            canvas.DrawColor(Background, SKBlendMode.Src);
        }

        using var clip = new SKAutoCanvasRestore(canvas, true);
        ClipRegion(canvas, value, frame);
        var groundCanvas = groundRecorder?.BeginRecording(PictureBounds(viewportInfo, frame), useRTree: true) ?? canvas;
        bool gpuPreparation = textures.GpuPreparation;
        // The texture-only experiment offloads foreground preparation. CPU
        // ground workers continue to consume the existing prepared CPU images.
        if (!GpuGround)
        {
            textures.GpuPreparation = false;
        }

        using var uncovered = groundRecorder is not null
            && (long)replayArea.Width * replayArea.Height >= LargeBandPixels
            ? new SKRegion(replayArea) : null;
        var groundDraw = terrain?.Work ?? DrawGround(groundCanvas, value, frame, detail, logicalDamage,
            uncovered: uncovered, reuseAtlas: reuseGroundAtlas);
        textures.GpuPreparation = gpuPreparation;
        using var groundPicture = groundRecorder?.EndRecording();
        var seed = banded && terrain is { SeedBands: true } ? terrain.Image : null;
        if (terrain is not null && seed is null)
        {
            DrawRaster(canvas, terrain.Image, frame.Scaling);
        }

        long foregroundStart = Stopwatch.GetTimestamp();
        terrainTicks += foregroundStart - start;
        var bounds = camera.VisibleBounds(value.Map, frame.Width, frame.Height);
        if (paintingRegion)
        {
            bounds = new(
                bounds.Left - 2,
                Math.Max(0, bounds.Top - 4),
                bounds.Right + 2,
                Math.Min(value.Map.Height - 1, bounds.Bottom + 4));
        }

        int bands = 0;
        if (!banded || !TryPaintForegroundBands(raster!, value, frame, labels, bounds, detail, groundPicture,
            replayArea, logicalDamage, uncovered, seed, out int objects, out bands))
        {
            if (seed is not null)
            {
                DrawRaster(canvas, seed, frame.Scaling);
            }

            if (groundPicture is not null)
            {
                canvas.DrawColor(Background, SKBlendMode.Src);
                canvas.DrawPicture(groundPicture);
            }
            objects = PaintForeground(canvas, value, frame, labels, bounds, detail, logicalDamage);
        }
        foregroundTicks = Stopwatch.GetTimestamp() - foregroundStart;
        var groundPixels = damage ?? ToBacking(SKRect.Create((float)frame.Width, (float)frame.Height), frame.Scaling);
        return new(
            MapRedraw.Full,
            bounds.TileCount(),
            objects,
            groundDraw.Batches,
            groundDraw.Used,
            groundDraw.Prepared,
            labels.Count,
            GroundTier: groundDraw.Tier,
            GroundDamagePixels: terrain?.Pixels ?? (long)groundPixels.Width * groundPixels.Height,
            ForegroundBands: bands,
            GroundReplayBands: groundPicture is null ? 0 : bands);
    }

    private bool batchingForeground;
    private bool preparingAtlas;
    private readonly MapForegroundCommands foregroundCommands = new();
    private long foregroundPlanTicks, atlasPrepareTicks, foregroundSubmitTicks;
    private int foregroundTraversals, foregroundCommandCount;

    private int PaintForeground(SKCanvas canvas, MapScene value, FrameKey frame, List<CityLabel> labels,
        MapVisibleBounds bounds, MapDetail detail, SKRect? damage)
    {
        if (gpuComposition && gpuFeatures.HasFlag(MapGpuFeatures.Atlas | MapGpuFeatures.Commands))
        {
            foregroundCommands.Reset();
            textures.BeginCommandRead();
            try
            {
                long started = Stopwatch.GetTimestamp();
                int objects = PaintForegroundCore(
                    new MapArtCanvas(foregroundCommands),
                    value,
                    frame,
                    labels,
                    bounds,
                    detail,
                    damage);
                long prepared = Stopwatch.GetTimestamp();
                foregroundPlanTicks += prepared - started;
                foregroundCommandCount += foregroundCommands.Count;
                foregroundCommands.Prepare(spriteAtlas);
                long submitted = Stopwatch.GetTimestamp();
                atlasPrepareTicks += submitted - prepared;
                foregroundCommands.Submit(canvas, spriteAtlas);
                foregroundSubmitTicks += Stopwatch.GetTimestamp() - submitted;
                return objects;
            }
            catch (MapCommandCapacityException)
            {
                foregroundCommands.Reset();
                textures.EndCommandRead();
                var requestedFeatures = gpuFeatures;
                gpuFeatures &= ~MapGpuFeatures.Commands;
                try
                {
                    return PaintForeground(canvas, value, frame, labels, bounds, detail, damage);
                }
                finally
                {
                    gpuFeatures = requestedFeatures;
                }
            }
            finally
            {
                foregroundCommands.Reset();
                textures.EndCommandRead();
                batchingForeground = false;
            }
        }
        if (gpuComposition && gpuFeatures.HasFlag(MapGpuFeatures.Atlas) && !preparingAtlas)
        {
            // Resolve all first-use sprites before submitting visible pixels.
            // Cold and warm frames then use the same atlas sampling path.
            using var preparation = SKSurface.CreateNull(
                (int)Math.Ceiling(frame.Width),
                (int)Math.Ceiling(frame.Height));
            spriteAtlas.BeginPreparation();
            preparingAtlas = true;
            long start = Stopwatch.GetTimestamp();
            try
            {
                PaintForegroundCore(preparation.Canvas, value, frame, labels, bounds, detail, damage);
            }
            finally
            {
                preparingAtlas = false;
            }
            foregroundPlanTicks += Stopwatch.GetTimestamp() - start;
            start = Stopwatch.GetTimestamp();
            spriteAtlas.FinishPreparation();
            atlasPrepareTicks += Stopwatch.GetTimestamp() - start;
        }
        long submit = Stopwatch.GetTimestamp();
        int count = PaintForegroundCore(canvas, value, frame, labels, bounds, detail, damage);
        foregroundSubmitTicks += Stopwatch.GetTimestamp() - submit;
        return count;
    }

    private int PaintForegroundCore(MapArtCanvas canvas, MapScene value, FrameKey frame, List<CityLabel> labels,
        MapVisibleBounds bounds, MapDetail detail, SKRect? damage)
    {
        foregroundTraversals++;
        batchingForeground = gpuComposition && gpuFeatures.HasFlag(MapGpuFeatures.Atlas);
        using var paint = new SKPaint { IsAntialias = true };
        using var font = text.Font(11);
        using var greyscale = SKColorFilter.CreateColorMatrix(Greyscale);
        using var bodyPaint = new SKPaint();
        var camera = frame.Camera;
        float zoom = (float)camera.Zoom;
        double tier = zoom * frame.Scaling;
        if (frame.Display.Grid || frame.Display.CityRadius || frame.Display.Ownership)
        {
            foreach (var (point, display) in camera.Visible(value.Map, frame.Width, frame.Height))
            {
                if (!value.InRegion(point))
                {
                    continue;
                }

                float x = (float)camera.ScreenX(display), y = (float)camera.ScreenY(point.Y);
                if (damage is { } patch
                    && !patch.IntersectsWith(SKRect.Create(x - 32 * zoom, y - 16 * zoom, 64 * zoom, 32 * zoom)))
                {
                    continue;
                }

                DrawTileOverlay(canvas, value, point, value.Tile(point), x, y, zoom, tier, frame.Display);
            }
        }

        int objects = 0;
        if (!frame.Display.Bare)
        {
            float featureZoom = zoom * (frame.Display.CityFeatureScale ?? 1);
            var remaining = frame.Moving is { } moving ? value.StacksWithout(moving) : null;
            preparedBodyTextures = overlappedBodyTextures = textures.CompleteBodyPreparation(admit: true);
            // A previous view at this scale may have shown different bodies.
            // Prepare the actual misses among currently admitted bindings.
            if (damage is null && preparedBodyTextures == 0 && textures.CanPrepare)
            {
                preparedBodyTextures = textures.Prepare(VisibleBodyBindings(value, bounds, remaining, frame.Display), tier);
            }

            foreach (var (point, display) in value.VisibleForeground(bounds))
            {
                var tile = value.Tile(point);
                var cell = ForegroundCell(value, point, remaining);
                // Keep the active stack out of the cached world. A departing actor
                // leaves its remaining stack here while the slide owns its body.
                bool focused = frame.Display.ShowsUnits && value.ActiveBody is { } active && active.Position == point &&
                    frame.Moving?.Contains(active.Target!.Value) != true;
                var unit = frame.Display.ShowsUnits && !focused && value.ShowsUnit(point) ? cell.Unit : null;
                bool remembered = MapScene.RememberedCity(tile);
                if (cell.City is not null || remembered)
                {
                    objects++;
                }

                if (focused || unit is not null)
                {
                    objects += cell.Count;
                }

                float x = (float)camera.ScreenX(display), y = (float)camera.ScreenY(point.Y);
                // Include custom marker anchors, shadows, badges, and antialiasing.
                if (damage is { } clipArea && !clipArea.IntersectsWith(BodyBounds(x, y, zoom)))
                {
                    continue;
                }

                float left = x - 32 * featureZoom, top = y - 32 * featureZoom;
                DrawTallImprovements(canvas, value, tile, left, top, featureZoom, tier, detail);
                if (cell.City is { } city)
                {
                    DrawCity(canvas, value, city, left, top, featureZoom, tier, detail, paint, font);
                }
                else if (remembered)
                {
                    canvas.Flush(spriteAtlas);
                    paint.Color = new(0xffc2b9a3);
                    canvas.DrawRoundRect(x - 4, y - 4, 8, 8, 2, 2, paint);
                }

                if (unit is { } visibleUnit)
                {
                    // Cell depth is in map-row order; stack/banner/body are layered together,
                    // so a later sprite cannot be promoted across an overlapping translucent one.
                    DrawUnit(
                        canvas,
                        value,
                        visibleUnit,
                        cell.Count,
                        x - 32 * zoom,
                        y - 32 * zoom,
                        zoom,
                        tier,
                        detail,
                        frame.Display,
                        paint,
                        bodyPaint,
                        font,
                        greyscale);
                }
                canvas.Flush(spriteAtlas);
            }
            if (frame.Display.ShowsUnits)
            {
                DrawPaths(canvas, value, camera, frame.Width, frame.Height);
            }
        }
        canvas.Flush(spriteAtlas);
        batchingForeground = false;
        PaintCityLabels(canvas, labels, frame, paint, font, damage);
        return objects;
    }

    private bool BeginFrameBodyPreparation(MapScene scene, FrameKey frame)
    {
        double tier = (float)frame.Camera.Zoom * frame.Scaling;
        if (frame.Display.Bare || Environment.ProcessorCount < 8 || !textures.CanPrepare)
        {
            return false;
        }

        // A pan can expose uncached city/unit art even after the initial frame.
        // Decode those admitted bodies while the terrain for this frame is built.
        var bounds = frame.Camera.VisibleBounds(scene.Map, frame.Width, frame.Height);
        var remaining = frame.Moving is { } moving ? scene.StacksWithout(moving) : null;
        return textures.BeginBodyPreparation(VisibleBodyBindings(scene, bounds, remaining, frame.Display), tier);
    }

    private static MapObjects ForegroundCell(
        MapScene scene,
        MapPoint point,
        Dictionary<MapPoint, MapObjects>? remaining) =>
        remaining is not null && remaining.TryGetValue(point, out var withoutMoving)
            ? withoutMoving
            : scene.Objects(point);

    private static IEnumerable<string> VisibleBodyBindings(
        MapScene scene,
        MapVisibleBounds bounds,
        Dictionary<MapPoint, MapObjects>? remaining,
        MapDisplay display)
    {
        foreach (var (point, _) in scene.VisibleForeground(bounds))
        {
            var cell = ForegroundCell(scene, point, remaining);
            if (cell.City is { } city && CityBinding(city) is { } art)
            {
                yield return art.Body;
            }

            if (!display.ShowsUnits)
            {
                continue;
            }
            if (scene.ActiveBody is { } active && active.Position == point)
            {
                yield return UnitBinding(active).Body;
            }
            if (scene.ShowsUnit(point) && cell.Unit is { } unit)
            {
                yield return UnitBinding(unit).Body;
            }
        }
    }

    private static SKColor Rgb(uint value) => new(0xff000000 | value);

    private SKColor Color(MapScene scene, CivilizationSlot slot) =>
        Rgb(textures.Color(scene.Annotations.ColorRole(slot)));

    private static SKColor Color(string role) => Rgb(Catalog.DisplayColors[role]);

    private void Sprite(
        MapArtCanvas canvas,
        string key,
        float x,
        float y,
        float zoom,
        double tier,
        SKPaint? paint = null,
        SKColor? tint = null)
    {
        if (!textures.HasImage(key) && !key.StartsWith("unit/", StringComparison.Ordinal)
            && !key.StartsWith("city/", StringComparison.Ordinal))
        {
            return;
        }

        var logical = textures.Logical(key);
        bool mask = batchingForeground && tint is not null && gpuFeatures.HasFlag(MapGpuFeatures.Masks);
        // DrawAtlas's DstIn takes instance color as destination and image alpha
        // as source. Ordinary multicolor art can share its resident alpha without
        // allocating a white intermediate or a color-specific prepared image.
        bool whiteMask = mask && gpuFeatures.HasFlag(MapGpuFeatures.MaskBatch);
        var image = textures.Get(key, tier, mask ? whiteMask ? SKColors.White : null : tint);
        var destination = SKRect.Create(x, y, logical.X * zoom, logical.Y * zoom);
        if (batchingForeground)
        {
            var atlasKey = new MapGpuSpriteAtlas.Key(key, image.Width, image.Height,
                whiteMask ? uint.MaxValue : !mask && tint is SKColor color ? (uint)color : null);
            if (canvas.Commands is { } commands)
            {
                commands.Add(new(MapForegroundCommands.Kind.Sprite, destination, Image: image, Key: atlasKey,
                    Sampling: Sampling, Paint: commands.Capture(paint), Tint: mask ? tint : null));
            }
            else if (preparingAtlas)
            {
                if (MapGpuSpriteAtlas.CanBatch(image, destination, paint))
                {
                    spriteAtlas.Collect(atlasKey, image);
                }
            }
            else
            {
                spriteAtlas.Draw(canvas.Immediate!, atlasKey, image, destination, Sampling, paint, mask ? tint : null);
            }
        }
        else
        {
            canvas.DrawImage(image, destination, Sampling, paint);
        }
    }

    private void DrawTallImprovements(MapArtCanvas canvas, MapScene scene, ObservedTile tile, float x, float y,
        float zoom, double tier, MapDetail detail)
    {
        if (detail != MapDetail.Full || tile.Terrain is null
            || (tile.Improvements & MapFeatures.Fortification) == 0)
        {
            return;
        }

        string key = MapTileArt.Airbase(tile)
            ? tile.AirbaseOccupant.Value?.Owner is CivilizationSlot aircraft
                ? Catalog.Factions[scene.Annotations.ColorRole(aircraft)].OccupiedAirbase
                : Catalog.Improvements["airbase"]
            : Catalog.Improvements["fortress"];
        Sprite(canvas, key, x, y, zoom, tier);
    }

    private void DrawCity(MapArtCanvas canvas, MapScene scene, ObservedMapCity city, float x, float y, float zoom,
        double tier, MapDetail detail, SKPaint paint, SKFont font)
    {
        canvas.Flush(spriteAtlas);
        var info = city.Details;
        var art = CityBinding(city);
        if (art is null)
        {
            paint.Color = info is null ? Unavailable : Color(scene, info.Owner);
            canvas.DrawRoundRect(x + 28 * zoom, y + 24 * zoom, 8 * zoom, 8 * zoom, 2, 2, paint);
        }
        else
        {
            Sprite(canvas, art.Body, x, y, zoom, tier);
        }

        if (info is null)
        {
            return;
        }

        var faction = Catalog.Factions[scene.Annotations.ColorRole(info.Owner)];
        SKColor owner = Color(scene, info.Owner);
        if (info.Garrison.Value == MapPresence.Present)
        {
            var anchor = art is null ? Catalog.FlagAnchor : textures.Flag(art.Body, Catalog.FlagAnchor);
            Sprite(canvas, faction.BrightFlag, x + anchor.X * zoom, y + anchor.Y * zoom, zoom, tier);
        }
        if (detail == MapDetail.Full && info.Population.Value is int population)
        {
            canvas.Flush(spriteAtlas);
            float size = Math.Max(8, 10 * zoom);
            float height = Math.Max(12 * zoom, 10);
            string number = population.ToString(CultureInfo.InvariantCulture);
            float width = BadgeWidth(font, paint, number, size, height);
            // Keep admitted annotations visible when the city's body selector
            // is withheld. Put the badge left of the marker and above the caption.
            var anchor = art is null ? default : textures.Marker(art.Body, art.Population);
            var badge = art is null
                ? SKRect.Create(x + 14 * zoom - width, y + 28 * zoom - height, width, height)
                : SKRect.Create(x + anchor.X * zoom, y + anchor.Y * zoom, width, height);
            Badge(canvas, paint, font, number, badge, size, owner, PopulationInk(owner));
        }
        if (detail == MapDetail.Full && info.Disorder.Value == MapPresence.Present)
        {
            Sprite(canvas, Catalog.Disorder, x + 16 * zoom, y + 6 * zoom, zoom, tier, tint: owner);
        }
    }

    private static CityArt? CityBinding(ObservedMapCity city) =>
        city.Details?.Appearance.Value is { } appearance ? Catalog.Cities[appearance.StockIndex] : null;

    internal static UnitArt UnitBinding(ObservedMapUnit unit) => unit.Owner.Value == 0 && unit.Type.Value == 46
        ? Catalog.Leader : unit.Type.Value < Catalog.Units.Count ? Catalog.Units[unit.Type.Value]
        : throw new InvalidDataException($"Unsupported unit-art identity {unit.Type.Value}");

    private void DrawUnit(
        MapArtCanvas canvas,
        MapScene scene,
        ObservedMapUnit unit,
        int count,
        float x,
        float y,
        float zoom,
        double tier,
        MapDetail detail,
        MapDisplay display,
        SKPaint paint,
        SKPaint bodyPaint,
        SKFont font,
        SKColorFilter greyscale)
    {
        canvas.Flush(spriteAtlas);
        var art = UnitBinding(unit);
        // Scale the 64×48 Modern frame about its bottom center so feet stay
        // on the tile. Replacement bodies keep their full frame and markers.
        var replacement = SelectedArt?.Image(art.Body);
        bool compact = replacement is null;
        float centerX = x + 32 * zoom, centerY = y + 32 * zoom;
        float bodyZoom = compact ? .8f * zoom : zoom;
        float bodyX = x + 32 * (zoom - bodyZoom);
        float bodyY = y + 48 * (zoom - bodyZoom);
        var shieldColors = textures.ShieldColors(scene.Annotations.ColorRole(unit.Owner));
        var state = unit.Details;
        var rearShadow = Color("stackShadow");
        bool sleeping = state.Order.Value == UnitOrder.Sleeping
            || state.StationaryAircraft.Value == MapPresence.Present;
        if (detail != MapDetail.Overview)
        {
            Sprite(
                canvas,
                art.Body,
                bodyX + 2 * bodyZoom,
                bodyY + 2 * bodyZoom,
                bodyZoom,
                tier,
                tint: count > 1 ? rearShadow : Color("unitShadow"));
        }
        if (sleeping && display.Sentry == SentryAppearance.Silhouette)
        {
            Sprite(canvas, art.Body, bodyX, bodyY, bodyZoom, tier, tint: Color("sentrySilhouette"));
        }
        else
        {
            bodyPaint.ColorFilter = sleeping ? greyscale : null;
            Sprite(canvas, art.Body, bodyX, bodyY, bodyZoom, tier, bodyPaint);
        }

        if (detail != MapDetail.Overview && state.Order.Value == UnitOrder.Fortified)
        {
            Sprite(canvas, Catalog.Improvements["fortified"], bodyX, bodyY, bodyZoom, tier);
        }

        var anchor = replacement?.Marker ?? art.Shield;
        int side = anchor.X < 32 ? -1 : 1;
        float shieldZoom = compact ? zoom / 2 : zoom;
        float badgeOffset = side * 18 * zoom;
        float shieldX = compact ? centerX + badgeOffset - 3 * zoom : x + anchor.X * zoom;
        float height = Math.Max(8 * zoom, compact ? 6 : 9);
        // At the full-detail threshold the order text reaches its height
        // floor. Lift the health bar just enough to keep both visible.
        float shieldTop = detail == MapDetail.Full ? Math.Max(6 * zoom, height - 3 * zoom) : 6 * zoom;
        float shieldY = compact ? centerY - shieldTop : y + anchor.Y * zoom;
        if (detail != MapDetail.Overview)
        {
            float outward = side * shieldZoom;
            if (count > 1)
            {
                float secondaryX = shieldX + 4 * outward;
                Sprite(canvas, Catalog.Shield, secondaryX + outward, shieldY + shieldZoom, shieldZoom, tier, tint: rearShadow);
                Sprite(canvas, Catalog.Shield, secondaryX, shieldY, shieldZoom, tier, tint: Rgb(shieldColors.Secondary));
            }
            Sprite(canvas, Catalog.Shield, shieldX + outward, shieldY + shieldZoom, shieldZoom, tier, tint: Color("unitShadow"));
        }
        Sprite(canvas, Catalog.Shield, shieldX, shieldY, shieldZoom, tier, tint: Rgb(shieldColors.Primary));
        canvas.Flush(spriteAtlas);
        if (!textures.HasImage(Catalog.Shield))
        {
            paint.Color = Rgb(shieldColors.Primary);
            canvas.DrawCircle(shieldX, shieldY + 10 * shieldZoom, 2, paint);
        }

        float barWidth = Math.Max((compact ? 4 : 9) * zoom, 3);
        float barHeight = Math.Max((compact ? 2 : 3) * zoom, 1);
        var bar = SKRect.Create(shieldX + zoom, shieldY + 2 * shieldZoom, barWidth, barHeight);
        PaintHealth(canvas, paint, bar, state.Health);
        if (detail == MapDetail.Full)
        {
            string order = OrderLabel(state);
            float size = Math.Max(7, (compact ? 8 : 9) * zoom);
            float width = Math.Max(12 * zoom, 11);
            float orderX = compact ? centerX + badgeOffset - width / 2 : shieldX;
            float orderTop = compact ? centerY + 6 * zoom - height : bar.Bottom + zoom;
            string work = state.Work.Value?.ToString(CultureInfo.InvariantCulture) ?? "";
            float workWidth = BadgeWidth(font, paint, work, size, compact ? 12 * zoom : Math.Max(18 * zoom, 16));
            // Spread the annotations across the diamond instead of stacking
            // them vertically over the unit in the next row.
            float workX = compact ? centerX - badgeOffset - workWidth / 2 : shieldX;
            float workTop = compact ? centerY - height / 2 : Math.Max(shieldY + 15 * zoom, orderTop + height + 1);
            if (order.Length != 0)
            {
                font.Size = size;
                float orderSize = Math.Clamp(size * (width - 2) / font.MeasureText(order, paint), 7, size);
                Badge(
                    canvas,
                    paint,
                    font,
                    order,
                    SKRect.Create(orderX, orderTop, width, height),
                    orderSize,
                    HudBackground);
            }
            if (count > 1)
            {
                string total = count.ToString(CultureInfo.InvariantCulture);
                float countWidth = BadgeWidth(font, paint, total, size, compact ? 12 * zoom : width);
                float countX = shieldX + width, countY = shieldY;
                if (compact)
                {
                    countX = centerX - countWidth / 2 - (work.Length == 0 ? badgeOffset : 0);
                    countY = work.Length == 0 ? workTop : centerY + height / 2;
                }
                Badge(canvas, paint, font, total, SKRect.Create(countX, countY, countWidth, height), size, HudBackground);
            }
            if (work.Length != 0)
            {
                Badge(
                    canvas,
                    paint,
                    font,
                    work,
                    SKRect.Create(workX, workTop, workWidth, height),
                    size,
                    HudBackground);
            }

            if (state.Veteran.Value == MapPresence.Present)
            {
                float radius = Math.Max(1, 1.3f * zoom);
                float veteranX = compact ? centerX : shieldX + (work.Length > 0 ? workWidth : 0) + radius + 2;
                float veteranY = compact ? centerY - 11 * zoom : workTop + height / 2;
                paint.Color = HudText;
                canvas.DrawCircle(veteranX, veteranY, radius, paint);
            }
        }
    }

    internal static string OrderLabel(MapUnitDetails details)
    {
        if (details.Waiting.Value == MapPresence.Present)
        {
            return "?";
        }

        if (details.Automated.Value == MapPresence.Present)
        {
            return "A";
        }

        return details.Order.Value switch
        {
            UnitOrder.None => "–",
            UnitOrder.Fortifying => "f",
            UnitOrder.Fortified => "F",
            UnitOrder.Sleeping => "Z",
            UnitOrder.Fortress => "Ft",
            UnitOrder.Road => "Rd",
            UnitOrder.Irrigate => "Ir",
            UnitOrder.Mine => "Mi",
            UnitOrder.Transform => "Tr",
            UnitOrder.Clean => "Cl",
            UnitOrder.Airbase => "Ab",
            UnitOrder.GoTo => "G",
            _ => ""
        };
    }

    internal static string? HealthBand(MapFact<MapHealth> fact)
    {
        if (fact.Value is not { } hp)
        {
            return null;
        }

        if (hp.Maximum <= 0 || hp.Remaining * 3 <= hp.Maximum)
        {
            return "healthRed";
        }

        return hp.Remaining * 3 <= 2L * hp.Maximum ? "healthYellow" : "healthGreen";
    }

    private static void PaintHealth(MapArtCanvas canvas, SKPaint paint, SKRect bar, MapFact<MapHealth> health)
    {
        paint.Color = HudBackground;
        canvas.DrawRect(bar, paint);
        if (health.Value is not { } hp)
        {
            paint.Color = Unavailable;
            canvas.DrawLine(bar.Left, bar.Bottom, bar.Right, bar.Top, paint);
            return;
        }
        paint.Color = Color(HealthBand(health)!);
        float fraction = hp.Maximum > 0 ? Math.Clamp((float)hp.Remaining / hp.Maximum, 0f, 1f) : 0;
        canvas.DrawRect(SKRect.Create(bar.Left, bar.Top, Math.Max(bar.Width * fraction, 1), bar.Height), paint);
    }

    internal static SKColor PopulationInk(SKColor fill)
    {
        double luminance = .2126 * Linear(fill.Red) + .7152 * Linear(fill.Green) + .0722 * Linear(fill.Blue);
        return luminance >= .179 ? SKColors.Black : SKColors.White;

        static double Linear(byte channel)
        {
            double srgb = channel / 255d;
            return srgb <= .04045 ? srgb / 12.92 : Math.Pow((srgb + .055) / 1.055, 2.4);
        }
    }

    private static float BadgeWidth(SKFont font, SKPaint paint, string value, float size, float minimum)
    {
        if (value.Length == 0)
        {
            return minimum;
        }

        font.Size = size;
        return Math.Max(minimum, MathF.Ceiling(font.MeasureText(value, paint) + 2));
    }

    private void Badge(
        MapArtCanvas canvas,
        SKPaint paint,
        SKFont font,
        string value,
        SKRect box,
        float size,
        SKColor fill,
        SKColor? foreground = null)
    {
        paint.Color = fill;
        canvas.DrawRoundRect(box, 2, 2, paint);
        font.Size = size;
        var line = text.Fit(value, box.Width - 2, font, paint);
        canvas.Save();
        canvas.ClipRect(box);
        paint.Color = foreground ?? HudText;
        var metrics = font.Metrics;
        text.DrawCentered(canvas, line, box.MidX, box.MidY - (metrics.Descent + metrics.Ascent) / 2, font, paint);
        canvas.Restore();
    }

    private sealed record CityLabel(string Text, SKRect Box, SKColor Owner);

    private List<CityLabel> PlanLabels(MapScene scene, FrameKey frame)
    {
        var labels = new List<CityLabel>();
        if (frame.Display.Bare || frame.Display.HideCityNames || MapTileArt.Detail(frame.Camera.Zoom) == MapDetail.Overview
            || scene.Map.Cities.Count == 0)
        {
            return labels;
        }

        using var paint = new SKPaint { IsAntialias = true };
        using var font = text.Font(11);
        var occupied = new HashSet<(int X, int Y)>();
        var camera = frame.Camera;
        float zoom = (float)camera.Zoom, size = LabelFontSize(frame);
        font.Size = size;
        float maximum = Math.Min(185, (float)frame.Width);
        var bounds = camera.VisibleBounds(scene.Map, frame.Width, frame.Height);
        foreach (var (point, display) in scene.VisibleLabels(bounds))
        {
            var cell = scene.Objects(point);
            if (cell.City is not { } city || cell.Name is not { Length: > 0 } name)
            {
                continue;
            }

            float x = (float)camera.ScreenX(display), y = (float)camera.ScreenY(point.Y) + 21 * zoom;
            var caption = text.Fit(name, maximum - 12, font, paint);
            if (caption.Text.Length == 0)
            {
                continue;
            }

            float width = caption.Width + 8;
            var box = SKRect.Create(x - width / 2, y - size, width, size + 4);
            if (box.Left < 0 || box.Top < 0 || box.Right > frame.Width || box.Bottom > frame.Height)
            {
                continue;
            }

            int left = (int)(box.Left / 20),
                right = (int)(box.Right / 20),
                top = (int)(box.Top / 10),
                bottom = (int)(box.Bottom / 10);
            bool free = true;
            for (int row = top; row <= bottom && free; row++)
            {
                for (int column = left; column <= right && free; column++)
                {
                    free = !occupied.Contains((column, row));
                }
            }

            if (!free)
            {
                continue;
            }

            for (int row = top; row <= bottom; row++)
            {
                for (int column = left; column <= right; column++)
                {
                    occupied.Add((column, row));
                }
            }

            labels.Add(new(caption.Text, box, city.Details is { } info ? Color(scene, info.Owner) : Unavailable));
        }
        return labels;
    }

    private static float LabelFontSize(FrameKey frame) => Math.Clamp((float)frame.Camera.Zoom * 11, 10, 22);

    private void PaintCityLabels(
        MapArtCanvas canvas,
        List<CityLabel> labels,
        FrameKey frame,
        SKPaint paint,
        SKFont font,
        SKRect? damage)
    {
        float size = LabelFontSize(frame);
        foreach (var (text, box, owner) in labels)
        {
            if (damage is { } clip && !clip.IntersectsWith(box))
            {
                continue;
            }

            Badge(canvas, paint, font, text, box, size, HudBackground);
            paint.Color = owner;
            canvas.DrawRect(box.Left, box.Top + 2, 2, box.Height - 4, paint);
        }
    }
}
