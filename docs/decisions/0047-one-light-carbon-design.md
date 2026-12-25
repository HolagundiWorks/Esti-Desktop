# ADR 0047: One light Carbon design for all apps

Status: accepted (the owner asked for it on 25 December 2026).

## Context

The Windows apps offered five themes, used IBM Plex Sans and had 32 DIP controls. The phone apps had moved to Noto Sans and 28 dp buttons. Each app kept its own copy of the colours.

## Decision

- Every app is light only, on Carbon's White theme. The theme setting is removed. A stored choice is ignored. Windows contrast themes still take priority.
- Windows uses native WinUI 3 controls with Fluent 2 behaviour and Carbon colours. The phone apps keep their current Material 3 interface. The UX is the same in all of them.
- Noto Sans replaces IBM Plex in the apps and in PDFs. `scripts/Build-NotoFonts.py` cuts three files from the variable font of the phone apps. They hold Latin, Greek and symbols. PDF text with other characters uses an installed font that has them.
- Controls are ultra compact: 28 for buttons, inputs and rows on Windows, and 13 for text.
- `assets/design-tokens/tokens.json` is the one source of values. CI compares the Windows files with it.

## Consequences

- Windows pages change from a white page with gray tiles to a light gray page with white tiles.
- People who worked in a dark theme lose it. Command density stays, so larger targets remain available.
- ARTO Takeoff keeps a dark drawing area, because CAD layer colours can't be read on white.
- The phone apps and their PC pages still have a dark theme until the [handover](../design/phone-and-web-handover.md) is done.
- This replaces the theme and font choices in earlier records and in the roadmap's evidence, which stay as history.
