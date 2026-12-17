# Key Assign roadmap

Key Assign is a Windows 11 keyboard layout editor. It edits what each key types,
graphically or as a text file, with dead keys, AltGr layers and prebuilt packs,
and installs the result in place of the layout in use. The requirements, with
their IDs, are in [REQUIREMENTS.md](REQUIREMENTS.md).

## Approach

- **One model, two editors.** `KeyAssign.Core` holds the layout model. The
  graphical editor and the text format are two views of it (R1.3).
- **Own layouts, never system files.** Windows' layout DLLs stay untouched. Key
  Assign builds its own DLL and swaps it into the user's input list (R4.3).
- **Reversible.** Snapshot before every install and restore on request (R4.6),
  as Extension Icons does with its icon overrides.
- **Spikes first.** Building, reading and installing layout DLLs, and sustained
  layers, are settled by spikes S1–S5 before the milestones that depend on them.

### Ways Windows can change keys

| Mechanism | What it does | Scope | Needs | Takes effect | Used for |
| --- | --- | --- | --- | --- | --- |
| Layout DLL (as built by MSKLC) | Everything a key types at each level, dead keys, AltGr | Installed per machine, chosen per user | Administrator to install | Right after selecting it, in most apps | The core of Key Assign (R3, R4) |
| Keyboard hook (`WH_KEYBOARD_LL`) | Any key behavior, while the app runs | Current user | A background process | Immediately | Possibly sustained layers (S4) |
| Text input processor (TSF) | Composes text, as input methods do | Current user | Registering a component | Immediately | Possibly sustained layers (S4) |
| `Scancode Map` (registry) | One key to another, or disabled | Every user, including sign-in | Administrator | After signing out | Simple remaps (R6.1) |
| Input list and settings | Order layouts, repeat rate, Sticky Keys | Current user | Nothing special | Immediately | Swapping layouts (R4.3), settings (R6.2) |

## Milestones

### M0. Skeleton (done)

Solution with a WPF app, Core library and xUnit tests; `ScancodeMap` encoder and
decoder; README, LEEME and MIT license.

### M1. Layout model and text format (done)

R1.2, R1.3, R1.4, R3.1, R3.3, R3.4, R5.1.

- Layout model in Core: keys by scan code, levels, dead keys with their tables,
  layers.
- The text format: specification in `docs/FORMAT.md`, a parser with line and
  column errors, and a writer that round-trips it.
- Tests with sample layouts, including the Cyrillic layer example.

### M2. Spikes (in progress)

S2 is complete: the [prototype](spikes/S2.md) reads the active, already loaded
layout by probing. S1 demonstrated DLL generation. Its installation check
belongs to [S3](spikes/S3.md), whose fixtures and test procedure are ready
for a throwaway VM. The remaining findings may change M4–M7.

### M3. Read and view (done)

R1.1 (read-only), R2.1, R2.4, R2.5, R4.1.

- Load the layout in use by probing it with `ToUnicodeEx`, as S2 showed
  (`docs/spikes/S2.md`), behind an interface with a fake for tests.
- Draw it on an ANSI or ISO keyboard, showing every level.
- Not in the MVP, by the owner's decision: the keypad and other extended keys, and
  the Ctrl levels (what a key types with Ctrl held). S2 does not read them, the model
  has no place for them, and the editor leaves them as they are.

Done so far: `IKeyboardApi` with a Windows implementation and a fake; `LayoutProber`
in Core (tests against the fake, including Caps Lock per key, dead key tables,
ligatures and a reported chain); the ANSI and ISO outlines (`PhysicalLayouts`); and a
read-only window that reads the layout in use and draws all four levels, with a
suggested shape and the keys a shape has no place for listed.
- The name is the one Windows shows: the handle is matched to its registry entry
  (`LayoutHandle`, `RegistryLayoutCatalog`) and its `Layout Display Name` resource is
  loaded, with `Layout Text` as the fallback.
- A layout that uses an IME (device id `0xE0xx`) is read as its base layout and the
  window warns that the input method's behaviour is not shown.
- D5 is not in the MVP: keys where Caps Lock gives a third value are read as the nearest
  behaviour and listed in the warning.

### M4. Graphical editor (done)

R1.1, R1.7, R1.8, R3.1–R3.4, R3.8.

- Edit keys, levels and dead keys on screen, with a typing test area.
- Undo and redo, and a diff against the starting layout.
- Make Right Alt act as AltGr (R3.2).

Done so far: the editing session in Core (`Layouts/Editing/`: `LayoutEditor` with undo
and redo, `LayoutDiff`, the R3.8 warnings in `LayoutCheck`, and `OutputInput` for typed,
pasted or `U+XXXX` values); a click on a key opens the key dialog (four levels, dead key
tick, Caps Lock per key); the window has Undo, Redo, the diff list and the warnings; and
the dead key table editor (R3.3): "Edit table…" in the key dialog opens a second keyboard
that shows what every key types after the dead key and edits the variants of the key you
click, each change one undoable step; and the typing test area (R1.7): a text box that
types with the layout being edited (`TypingSimulator` in Core, driven by the key's scan
code, Shift, AltGr, Caps Lock and a pending dead key), with Right Alt as AltGr inside it.
Right Alt as AltGr (R3.2) needs no setting of its own: Windows treats Right Alt as AltGr
when a layout has any AltGr output (`KLLF_ALTGR`, which the S1 builder already sets), so
`Layout.UsesAltGr` is derived, the window says which it is, and an edit that changes it
warns.
Layers (R3.4): the dead key table editor has a "Fill the table with an alphabet" section
(`LayerBuilder`): a ready-made alphabet (Cyrillic and Greek, phonetic) or the person's own
pairs of keys and results, with capitals, keeping or replacing what the table already has,
in one undoable step. A layer is one-shot; the sustained kind is R3.6 (S4).

D5 is not in the MVP, by the owner's decision: keys whose Caps Lock gives a third value
stay read as the nearest behaviour, with a warning, and the editor treats them so.

### M5. Build and install (MVP)

R4.2–R4.8.

- Build the layout DLL for x64, x86 and ARM64, written directly as S1 showed
  (`docs/spikes/S1.md`), with no MSKLC or compiler.
- Install it, swap it into the input list, and update it transparently.
- Snapshot, restore and uninstall everything.

The MVP is M1–M5: edit the layout in use graphically or as text, with AltGr dead
keys and one-shot layers, and install it transparently.

### M6. Packs and chained dead keys

R3.5, R5.2, R5.3.

- The prebuilt packs, with key choice and clash reports.
- Chained dead keys, if S5 confirms they work. S2 found four shipped layouts that
  use them (German Extended E1 and E2, BÉPO, Cherokee Phonetic); the model and the
  reader must handle a dead key whose result is another dead key.

### M7. Sustained layers

R3.6, R3.7, using the mechanism S4 chose, with the on-screen indicator.

### M8. More physical layouts and other changes

R1.5, R1.6, R2.2, R2.3, R6.1–R6.3: JIS, ABNT2 and KS; size variants; external
editor reload; `.klc` import and export; `Scancode Map` remaps and keyboard
settings.

### M9. v1.0

R7.3, R7.5: installer, smoke-test checklist, English and Spanish UI,
accessibility pass, and a landing page at `keyassign.ilecto.app`.

## Open decisions

- **D1. Text format:** Key Assign's own format (readable, with comments, as
  R1.2 asks), with `.klc` only as import and export, or `.klc` as the main
  format? `.klc` is UTF-16 and can't express layers, sustain or packs.
- **D2. Relation to MSKLC and PowerToys Keyboard Manager:** Key Assign covers
  MSKLC's ground (MSKLC hasn't been updated in years; S1 checks its ARM64 and
  chained dead key support) and differs from PowerToys, which remaps keys
  through a hook rather than editing layouts. Should the README position it
  against them?
- **D3. Packaging:** unpackaged with an installer, as planned for Extension
  Icons, or MSIX? Installing layout DLLs needs administrator rights either way.
- **D5. Caps Lock with a third value (from S2). Not in the MVP, by the owner's decision:** 24 shipped layouts give Caps
  Lock a result that is neither the Normal nor the Shift one (Czech's `ě` / `2` /
  `Ě`). Extend `CapsBehavior` with an explicit Caps Lock output (as Windows does
  with `SGCAPS`), or read those keys with a warning and write them as the nearest
  behaviour? Until decided, such keys are read as the nearest behaviour and warned about,
  and M5 writes that approximation.
- **D4. Default sustain key:** which key locks a layer by default, such as
  AltGr+Space or pressing the dead key twice?
