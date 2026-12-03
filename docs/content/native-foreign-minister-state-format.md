# Foreign Minister continuation: OC2FOR01

This inert component retains P07 report navigation and its accepted Contact
action. It grants no command or reply authority and contains no world, process,
rules or RNG. The enclosing owner must restore those independently. Integrating
this component into desktop owner saves is a separate delivery step.

The envelope is eight ASCII bytes `OC2FOR01`, the fields below, then SHA-256 of
all preceding bytes. Maximum complete size is 8 MiB. Integers are little endian;
flags are exactly byte 0 or 1. Strings use the native owner's i32 UTF-16 code-unit
length and u16 units, with -1 for null and a 65,536-unit limit. This preserves NUL
and unpaired surrogates. Required text cannot be null. Nullable i32 values use a
presence flag and then i32. Counts below are nonnegative i32 and bounded by their
stated limits. Unknown views, governments or treaties, malformed states, checksums
and trailing bytes reject; byte-backed rule enums cannot narrow an out-of-byte-range
stored integer.

The top-level fields, in order:

1. View byte: 0 contacts, 1 intelligence, 2 attitude, 3 advance list, 4 advance help.
2. Foreign-report presence. If present: actor i32, captured intelligence flag,
   contact count (maximum 7), then each contact followed by nullable gold and
   nullable military count.
3. Embassy presence and, if present, the embassy fields below.
4. Chooser, current prompt, embassy prompt and advance-list prompt, each using the
   existing native-owner `InteractionSpec` value encoding, including presence.
5. Nullable selected civilization i32 and preparation counter i32.
6. Meeting presence and, if present, the Contact fields below.

A contact stores civilization i32, title/leader/civilization strings, attitude
category i32, attitude string and treaty i32 (0 none, 1 war, 2 alliance, 3 peace,
4 ceasefire). Contacts retain ascending unique civilization slots and exact
captured text. Restore does not appraise, look up replacement names or expand
the admitted list from current world state.

An embassy stores actor i32, contact, government i32, government name, three
signed-byte traits (aggression, civilization, expansion), nullable capital text,
gold i32, nullable military and research i32, nullable research name, then:

- Relations: count (maximum 7), civilization i32, title/leader/name strings and
  treaty i32 per row.
- Advances: count (maximum 100), advance i32, name, category i32, epoch i32 and
  unknown-to-local flag per row. Raw byte-valued category/epoch inputs remain
  available; invalid classifications simply have no illustration.
- Cities: count (maximum 256), native-owner `CityTarget` (u16 slot, u32 token),
  name, capital flag and nullable wonder-production text per row.

Relations, advances and cities retain ascending unique identities. The captured
embassy must match the report actor and selected admitted civilization. Help
targets must identify an advance in that captured report. Back navigation uses
its retained prompts. Draft attitude state has all nine choices and no accepted
attitude write; accepted changes are already in the separate world image.

Contact stores actor i32, target i32, call string, started flag, prior permission
presentation-failure flag, permission presence and optional length-prefixed
`OC2CON01` kind-7 block, prepared event prompt, denied prompt, audience presence,
and optional length-prefixed kind-6 block followed by its prepared prompt.
Each block uses nonnegative i32 byte length and the contact codec's 8 MiB bound. A started
nonterminal Contact has exactly one permission, denial or audience child. Calls,
participants, player initiation and (-1,-1) focus must agree. Permission is
captured before actions; consumed or changed event data does not replace it.

Prepared nested prompts must match the actual child's offered values, target,
recipient and cancellation semantics. Restoration checks recipient routing
against the supplied local owner. It reattaches the actual event/audience child
without replaying report appraisal, Contact publication, completed event actions,
gifts or other committed effects. Accepted replies and their authority remain
the enclosing command owner's responsibility.
