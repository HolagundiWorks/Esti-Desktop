# ARTO and COBIT brand assets

`logos/arto-*`, `logos/cobit-*`, `icons/arto.*` and `icons/cobit.*` are the marks in use, drawn from the shapes in the ARTO and COBIT phone apps. The apps are light, so they show the light files. High Contrast and the WPF header use the dark ones.

| Location | Format and use | Provenance |
| --- | --- | --- |
| `logos/` | SVG masters and PNG exports. WinUI ships the PNGs. WPF uses geometry derived from the dark master. | ARTO and COBIT marks, covered by the [trademark policy](../../TRADEMARK_POLICY.md). |
| `icons/` | ICO for the Windows executables and installers, SVG masters and one 64 px PNG for WPF. | Derived from the same marks. |
| `splash/` | BYLO Calc launch artwork. | Supplied BYLO brand kit. |
| `reference/` | The original ESTi artwork and concept board, kept as source references only. | Supplied ESTI brand kit. |
| [Noto Sans fonts](../../src/Esti.UI.Carbon/Fonts) | Desktop TTF assets. | Noto Sans under the bundled [OFL](../../src/Esti.UI.Carbon/Fonts/OFL.txt). |

Colors, sizes and the font for functional UI come from the [shared design tokens](../design-tokens/tokens.json).

BYLO Calc uses the supplied [logo](logos/bylo-calc.png) and [launch artwork](splash/bylo-calc.png). The [Windows icon](icons/bylo-calc.ico) contains scaled copies of the supplied logo for app and installer surfaces. The files of the earlier ESTi mark are in Git history before December 2026.
