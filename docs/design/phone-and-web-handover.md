# Handover: light theme and shared tokens for the phone apps and PC pages

For whoever works on the ARTO and COBIT phone apps. The rules are in the [UI and UX guidelines](ui-ux-guidelines.md). Checked on 25 December 2026 by reading both apps' source, without changing it.

**Already right.** The light colours in `Tokens.java` and `res/values/colors.xml` equal the shared tokens. The type scale, 28 dp buttons, 32 dp inputs, 36 dp rows and Noto Sans on the phone match too. Keep the current phone UI.

## Phone, in both apps

1. **Light only.** In `Look.java`, always set `MODE_NIGHT_NO` and use `Tokens.LIGHT`. Remove the Theme row from the settings, and ignore the stored `theme` value.
2. In `res/values/styles.xml`, change the parent `Theme.Material3.DayNight.NoActionBar` to `Theme.Material3.Light.NoActionBar`. Delete `res/values-night/colors.xml`.
3. Remove the dark half of `Tokens.java` and the dark round of `DesignTest.java`. The PDFs are not affected.
4. Replace `res/values/colors.xml` with [colors.xml](../../assets/design-tokens/android/colors.xml). The values are the same.
5. Update `docs/design-standard.md`: theme, and a link to the shared guidelines. Its COBIT copy lacks some of the ARTO copy's rows.

## PC pages: `assets/web.html` in ARTO, `assets/web/index.html` in COBIT

The address, pairing and protocol stay as they are. Only the look changes.

1. **Light only.** Move the values of `:root[data-theme=light]` into `:root`, remove the dark values and the theme choice at the foot, and set `color-scheme: light`.
2. **Noto Sans.** The page asks for IBM Plex Sans from `/font.ttf`. Serve `NotoSans.ttf` there, rename the family in `@font-face` and `body`, then delete the IBM Plex files that nothing else uses.
3. **Ultra compact**, from [tokens.css](../../assets/design-tokens/tokens.css): text 14 to 13, buttons, inputs and table rows 32 to 28, tall rows and toolbars 40 to 32, the header 48 to 40.
4. `DesignTest.page` looks for `data-theme=light` and `prefers-color-scheme`. Change those two checks to match a light-only page. Keep the ones for `forced-colors`, `prefers-reduced-motion` and focus.

## Done when

Both apps build, `DesignTest` passes, and with the phone in dark mode the app, its widgets and the PC page all stay light.
