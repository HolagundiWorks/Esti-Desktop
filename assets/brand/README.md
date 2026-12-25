# ARTO and COBIT brand assets

`logos/arto-*`, `logos/cobit-*`, `icons/arto.*` and `icons/cobit.*` are the marks in use, drawn from the shapes in the ARTO and COBIT phone apps. Use the dark files on dark surfaces and the light files on light ones. The `esti-*` files below are the earlier mark, kept for reference.

## Earlier ESTi mark

Construction estimation desktop application.

## Logo
The vector master is a manual geometric reconstruction of the supplied logo, not the original vector source. Preserve the tall proportions, blue connecting stroke and lowercase i. Brand blue #0530AD is sampled from the original raster. Use black or white lettering according to background. No gradients in the master. Maintain at least one stroke width of clear space; prefer 48 px or larger for the full mark. Inspect small icons before release.

## Desktop implementation
Use ICO for Windows executable and installer; SVG for scalable in-app branding; PNG where vector support is unavailable. Use IBM Plex Sans for interface text and IBM Plex Mono for numeric data where appropriate. Use Carbon design tokens for functional UI, including accessible theme-specific action colors; brand blue is not a universal action color. Keep estimate grids compact and aligned. Backgrounds are optional desktop/splash artwork.

## Notes

BYLO Calc uses the supplied [logo](logos/bylo-calc.png) and [launch artwork](splash/bylo-calc.png). The [Windows icon](icons/bylo-calc.ico) contains scaled copies of the supplied logo for app and installer surfaces.
The concept board records the original direction. Use the master artwork and colors for production.

| Location | Format and use | Provenance |
| --- | --- | --- |
| `logos/` | SVG masters and PNG exports. WinUI ships the light and dark PNGs. WPF uses geometry derived from the dark master. | Supplied ESTI mark, covered by the [trademark policy](../../TRADEMARK_POLICY.md). |
| `icons/` | ICO, SVG and PNG size variants. NSIS and the hosts use the blue ICO. WPF also uses the 64 px blue PNG. | Derived from the ESTI mark. |
| `backgrounds/`, `reference/`, `tokens/` | Design graphics, original references and CSS/JSON design tokens. | Supplied ESTI brand kit. |
| [IBM Plex fonts](../../src/Esti.UI.Carbon/Fonts) | Desktop TTF assets. | IBM Plex under the bundled [OFL](../../src/Esti.UI.Carbon/Fonts/OFL.txt). |
