# Shared design on the phone and PC pages

For whoever changes the look of a phone app or the page it serves to a PC. The rules are in the [UI and UX guidelines](ui-ux-guidelines.md) and the values in [tokens.json](../../assets/design-tokens/tokens.json).

ARTO, COBIT, ARLU and ACAL on the phone are light only and use Noto Sans, checked in their source on 25 December 2026. Keep the current phone UI.

## Where the values are

| In each phone app | Holds |
| --- | --- |
| `res/values/colors.xml` | The colours. Copy it from [colors.xml](../../assets/design-tokens/android/colors.xml), which is generated. |
| `Tokens.java`, `Type.java`, `Md.java` | The same colours, the type scale and the component sizes in code |
| `res/values/styles.xml` | The light Material 3 theme. There is no `values-night` folder. |
| `assets/web.html` in ARTO, `assets/web/index.html` in COBIT | The PC page. Its values follow [tokens.css](../../assets/design-tokens/tokens.css). |
| `DesignTest.java` | Checks the values, and that the page honours forced colours, reduced motion and focus |

## To change a value

1. Change `tokens.json` here and run `scripts/Export-DesignTokens.ps1` and `scripts/Test-DesignTokens.ps1`.
2. Copy the generated colours to each app and change the same value in its code and PC page.
3. Build each app and run its tests. With the phone in dark mode, the app, its widgets and the PC page stay light.

The address, pairing and protocol of the PC page are not part of the design. Leave them as they are.
