# Release notes

The notes of every release, the newest first. A section belongs to a version without its BUILD number (`## 2.0.0`): the releases of the same code (2.0.0.0, 2.0.0.1, …) share it. The release workflow puts the section of the tag into the GitHub release, with the downloads, and refuses a tag that has no section. A paragraph or an item is one line: GitHub shows every line break of a release.

## 2.7.2

- **Trends from the keyboard:** in the Trends window the Left and Right arrows pan the chart, Ctrl + Right zooms in and Ctrl + Left zooms out (Cmd instead of Ctrl on macOS). The latest visible session stays in place while zooming.

## 2.7.1

- **User guide in the Help menu:** **Help › User guide (English)** and **Help › Felhasználói kézikönyv (magyar)** open the guide as a PDF in the default PDF viewer of the system. The guides are installed with the application, so they work without an internet connection.

## 2.7.0

- **.NET 11:** the application now runs on .NET 11. The installers bring their own runtime, so there is nothing else to install.
- **Updated components:** the user interface library (Avalonia 12.2.2), the .NET runtime libraries (11.0.1) and the settings serializer (Promptuarium.Serializer 8.5.4) are updated to their latest versions. Settings, statistics and backups are unchanged and compatible with earlier 2.x versions.

## 2.6.3

- **Hungarian user guide in the first person plural:** the Hungarian user guide no longer addresses the reader informally ("ha megnyomod"); it now says "ha megnyomjuk", as Hungarian manuals usually do.

## 2.6.2

- **Shorter About window:** the About window lists only the major features, in one line each.
- **"Practice completed."** now ends with a full stop.

## 2.6.1

- **DM Mono for the copy:** the received text box uses DM Mono by default, a monospace font now bundled with the application (SIL Open Font License 1.1), so it is available on every system without installing it. It is also offered in **UI settings › Received text font**. A settings file you have already saved keeps the font it names (Cascadia Mono, the old default): pick DM Mono there to switch.

## 2.6.0

- **Trends: no SNR without noise:** sessions practised without noise no longer show an SNR on the Trends chart; the green SNR band breaks across them (like the QSB line across sessions without fading), and hovering one says *SNR: off*.
- **Trends remember what you looked at:** the Trends window opens with the series you left switched on, and zoomed to the same number of days you last zoomed to, counted back from your newest session. Zoom out fully to see every session again.
- **Settings file reorganised:** the user interface settings are grouped under `UiPreferences` (`Practice`: received text font and revealing the sent text; `Trends`: the chart's series, zoom and error rate axis ceiling; `Analytics`: the confusion half-life and the correlation window). These values are not carried over from an older settings file: they start from their defaults once.

## 2.5.4

- **Auto-adjust SNR / QSB depth only when they can work:** in the settings, **Auto-adjust SNR** and its step are greyed out while no noise type is selected, and **Auto-adjust QSB depth** and its step while QSB is off. The tick is kept and takes effect again when noise or QSB is switched back on.

## 2.5.3

- **Confusion matrix tooltips:** hovering a cell of the Confusions heatmap names the pair: *B → D* means B was sent and D typed.

## 2.5.2

- **Correlation charts respect the error rate axis ceiling:** the error rate axis of the three Correlation tabs now stops at the **Error rate axis ceiling** of the UI settings, like the Trends chart, instead of stretching to the worst session; a session above the ceiling is drawn on the top edge, and hovering it still shows its real error rate.

## 2.5.1

- **Save result in the main window:** the result is now saved with the **Save result** button next to **Check result** in the main window, without having to open the result window: it scores the copy as it stands and saves it. The result window only shows the result and closes with **Close** (or Esc). A session is still saved once.

## 2.5.0

- **Error rate axis ceiling:** the error rate axis of the Trends chart now stretches to fit your sessions, in steps of 5 %, up to a ceiling you set in the UI settings (**Error rate axis ceiling**, 5 to 100 %, default 25 %). Until now it was fixed at 25 %.
- **Updated settings serializer:** Promptuarium.Serializer 8.5. Settings, statistics and backups are unchanged and compatible with earlier 2.x versions.
- **Settings checked on import:** a damaged settings file in a backup is refused with the exact problems found (Promptuarium.Serializer 8.5 validation).

## 2.4.3

- **Updated components:** the user interface library (Avalonia 12.2), the .NET runtime libraries (10.0.15) and the settings serializer (Promptuarium.Serializer 8.4.1) are updated to their latest versions. Settings, statistics and backups are unchanged and compatible with earlier 2.x versions.

## 2.4.2

- **Settings unchanged under a newer serializer:** the settings are now read and written by Promptuarium.Serializer 8.4. Your `settings.prmt` and `windows.prmt` keep their format (`PRMT:CFG1-LE`), so settings and backups move freely between this and earlier 2.x versions.
- **2.4.2.2:** the `.rpm` package is now built on Rocky Linux 9 and test-installed before release.

## 2.4.1

- **Always dark:** the application now uses its dark theme on every system; on a light desktop theme some windows used to show dark text on dark panels.
- **User guides:** detailed guides with pictures in English and Hungarian, as A4 PDFs, attached to every release and in the `docs` folder of the repository.
- **2.4.1.1:** the user guides no longer show an empty table heading above some chapters.

## 2.4.0

- **The correlation window has three tabs:** besides speed, your error rate is now also plotted against the signal-to-noise ratio (sessions with noise) and against the QSB fade depth (sessions with QSB), each with its own fitted line and summary. An analysis window of 0 days shows only today's sessions.
- **Auto-adjusting noise and fading:** in the new Auto-adjust group of Settings › Practice, next to the auto-adjusting WPM, you can also make the signal-to-noise ratio and the QSB depth follow your results. After a passed session the SNR drops and the fade deepens by the step you set (in dB, 3 dB by default); after a failed one they go back the same way. They use the same decision and window as the WPM, work only while noise or QSB is on, and, like the WPM, live in memory only: they restart from the Noise tab's SNR and fade depth. The status bar shows the SNR and QSB depth the next session will use, and the saved statistics record the values actually played.

## 2.3.0

- **Items repeated as in a real QSO:** every topic now sends each item a random number of times in a row, between a minimum and a maximum you set below its list on the Topics tab of Settings. By default callsigns, cities and names come twice (`LACI LACI`, `NOVI SAD NOVI SAD`), abbreviations and the lines of your own text once. Random groups are never repeated; the mixed topic repeats each item as its own topic would. You copy each item once: the repetitions are there to help you hear it, and the check, the revealed text and the result window show it once.
- **Your own text goes line by line:** each line of the custom text is one item, repeated as a whole (`CQ DE HA5XYZ CQ DE HA5XYZ`), and "Shuffle lines" (formerly "Shuffle words") mixes the lines, not the words. Write one word per line to shuffle words as before. Like a multi-word city, a line is one row in the result window.

## 2.2.2

- **The result window shows spaces in multi-word items:** a city, name or abbreviation of several words (`CAPE TOWN`, `LITTLE JOHN`, `QSL VIA BURO`) is shown with ordinary-looking spaces that keep it on one line, instead of the underscores 2.2.1 showed.
- **The Linux installers state their license:** the .deb and .rpm now carry AppStream metadata, so the software center shows PentaGrammata by name with its MIT license instead of warning that the license is unknown.
- **The Windows installer lets you choose the components:** besides the application, which is always installed, you can choose whether to create the Start Menu shortcuts and the Desktop shortcut.

## 2.2.1

- **Multi-word cities, names and abbreviations stay together:** an entry such as `NEW YORK`, `FRANKFURT AM MAIN`, `LITTLE JOHN` or `QSL VIA BURO` is one item. You type it with ordinary spaces as before; the result window now shows it in one row and still scores it word by word. An underscore you type counts as a space. Your custom text stays word by word.

## 2.2.0

- **Practice topics:** a new Topic dropdown on the main window chooses what a session sends: random 5-character groups, callsigns (EMEA or worldwide), cities, names, ham abbreviations and Q-codes, your own text, or all of them mixed. The character set applies to groups (and the groups of the mixed topic) only, and the duration to every topic but your own text.
- **Topics tab in Settings:** edit the callsign patterns (`#` is a random digit, a lowercase letter a random letter, so `HA#xyz` gives e.g. `HA5ABC`), the cities, names and abbreviations, one per line, kept in alphabetical order. The custom text moved here from the Practice tab, with a new option to shuffle its words. The Character sets tab now follows Topics, before Audio.
- **Settings remember their major version:** `settings.prmt` now records the major version of PentaGrammata that saved it. If a future major version cannot use your settings, it keeps your old file in the `backups` folder, starts from its defaults and tells you where the old file is. Your current settings are kept as they are. A backup made by another major version cannot be imported, and you are told why before anything is replaced.
- **Your custom text is now a topic:** if you used a custom text before, choose "Custom text" in the Topic dropdown to hear it again; until then sessions send random groups.

## 2.1.5

- **Check result scores your corrected copy:** if you fix a mistake in the received text after checking the result, checking again now compares the corrected text instead of showing the first comparison. A result you already saved stays as it was saved.
- **Auto-adjust WPM decides when you save:** checking a result no longer changes the speed; saving it does, based on the result you saved. A session you never save does not count, and correcting your copy before saving counts the corrected result.

## 2.1.4

- The About window is up to date: it describes auto-adjust WPM as it works now (your last session, or the average of your last N) and lists Restore next to backup export and import.

## 2.1.3

- **Auto-adjust WPM reacts to the session you just finished:** the window size now defaults to 1 instead of 3. This applies to new profiles; a window size you already saved stays as it is, and you can change it in Settings.
- The About window describes backups correctly: a `.prmt` archive, not a ZIP, without the window sizes.

## 2.1.2

- **Import accepts only backups signed `PRMT:PPAK1-LE`**, the signature of 2.1.1, compared byte by byte. Any other file is refused before anything is replaced.
- Backups made by 2.1.0 (signed `PRMT:PPAK1`) can no longer be imported, and Restore can not use the automatic backups 2.1.0 made before an import.

## 2.1.1

- The settings files explain themselves: `settings.prmt`, `windows.prmt` and the settings in a backup carry a comment for every setting (what it is, in which unit), shown by Promptuarium's `pedit` and PStudio. Reading ignores the comments, so the files of 2.1.0 are read as before.
- Backups are written in Promptuarium's specified ppak format, [PPAK1-LE](https://github.com/fuszenecker/Promptuarium/blob/master/tools/PPak/PPAK_FORMAT.md) (signature `PRMT:PPAK1-LE`). The backups made by 2.1.0 can still be imported.

## 2.1.0

- The settings are read and written by [Promptuarium.Serializer](https://www.nuget.org/packages/Promptuarium.Serializer/), the serializer of the Promptuarium package, instead of PentaGrammata's own. The files stay the same (`settings.prmt` and `windows.prmt`, `PRMT:CFG1-LE`), so the settings of 2.0 are kept. The format is specified in [SERIALIZER_FORMAT.md](https://github.com/fuszenecker/Promptuarium/blob/master/SERIALIZER_FORMAT.md).
- **Backups are Promptuarium files.** File → Export saves a single `.prmt` file (`pentagrammata-backup-YYYY-MM-DD.prmt`) instead of a ZIP, with the settings and the practice statistics; the automatic backups made before an import or a restore are `.prmt` files too. Promptuarium's `ppak` tool can list, verify and unpack them.
- Window sizes are no longer part of a backup: every installation keeps its own.
- ZIP backups made by earlier versions can not be imported any more.

## 2.0.0

The settings and the window sizes are stored in Promptuarium containers instead of JSON files.

- **The settings start from the defaults after upgrading.** They move from the per-user `appsettings.json` to `settings.prmt`, a Promptuarium container in the `PRMT:CFG1-LE` format ([CONFIG_FORMAT.md](https://github.com/fuszenecker/PentaGrammata/blob/2.0.0.0/docs/CONFIG_FORMAT.md)), and the old file is not migrated. The practice statistics are kept.
- The window sizes move from `window-sizes.json` to `windows.prmt` (the windows open in their default sizes once).
- The bundled defaults are a `settings.prmt` too; the per-user file is layered on top of them, member by member, so it holds only what was changed.
- Backups (File → Export) carry `settings.prmt` and `windows.prmt`. A backup made by an earlier version still restores the practice statistics, but not its settings and window sizes.
- The bundled `appsettings.json` keeps only the logging settings.

## 1.15.1

- The File menu has an Exit item.
- A new Edit menu: Undo, Redo, Cut, Copy, Paste and Select all on the received text.

## 1.15.0

- Native audio on macOS (AudioToolbox) instead of the placeholder player.
- 1.15.0.1 and 1.15.0.2 update the libraries (Avalonia, Microsoft.Extensions, SQLite, …); 1.15.0.3 adds a macOS disk image (Apple Silicon, not signed) to the installers.

## 1.14.3

- The heavy work (rendering the audio, analysing the sessions) runs off the user interface thread, so the windows stay responsive.
- Import keeps a backup of the current data, and File → Restore brings it back.
- Scoring treats the prosigns (`<ar>`, `<sk>`, …) as single symbols.
- Fixes: a session result is saved once only, and the settings are saved reliably.

## 1.14.2

- New default settings.
- The summary row of the trends dialog is centred.
- Internal clean-up of the layers (no visible change).

## 1.14.1

- Fix: importing a backup no longer wipes the character sets.
- The About dialog and the documentation describe the backup export and import.

## 1.14.0

- A File menu with Export and Import: the settings, the practice statistics and the window sizes in one ZIP file, with a dated name. Import asks for confirmation, and the imported data takes effect at once, without a restart.
- Fix: the grey surface of the trends chart is drawn where the chart is, edge to edge.

## 1.13.4

- The correlation dots show their age: the older a session in the window, the fainter its dot; today's sessions are yellow.

## 1.13.3

- The correlation window draws the current error threshold as a red line, so the sessions above it read as failed.

## 1.13.2

- The clipping warning reads `clipping`.

## 1.13.1

- The settings dialog warns when the audio and noise settings will clip (with the peak level and the share of clipped samples), computed by the real signal chain. Saving is not blocked.

## 1.13.0

- Analysis → Correlation: every session of a rolling window (default 10 days) as a dot at its average speed and error rate, with the least-squares line, a ±1σ band, and the Pearson r, R² and slope.
- A new character set, `Extended+`, with more punctuation.

## 1.12.2

- The trends chart shades the daily speed range: from the lowest to the highest average speed of the day's sessions that stayed below their error threshold.
- The About dialog is updated.

## 1.12.1

- The About dialog and the README describe QSB.

## 1.12.0

- QSB (signal fading): the signal fades in and out unpredictably, with an adjustable depth (1–40 dB) and period (1–20 s), on the new Noise tab of the settings; the AGC reacts to it as a real receiver would.
- A round settings button next to the received text.
- The SNR band of the trends chart is scaled over all sessions, not only the visible ones.

## 1.11.6

- The confusion matrix has zebra stripes, and its red deepens with the confusion score.

## 1.11.5

- The trends chart shows each day's maximum average speed (of the sessions below the error threshold) as a yellow area; the character and average speed lines have distinct colors.

## 1.11.4

- AGC peak gain: a limit on how much the AGC may boost a weak signal or the noise floor.
- 1.11.4.1 improves the superencode helper script; 1.11.4.4 builds the Windows installer on Windows.

## 1.11.3

- New default buttons in the dialogs.

## 1.11.2

- Fix: the character set text box.

## 1.11.1

- The Linux packages can be built in Podman containers (Ubuntu LTS and Rocky Linux), with nothing but Podman on the host.
- A new About dialog.

## 1.11.0

- The trends can be exported to CSV.
- The practice statistics are saved more robustly (no "database is locked"), the session times are in UTC, and the last change of the settings is no longer lost at exit.
- A large internal clean-up of the architecture.

## 1.10.0

- Auto-adjusting speed: after each session, the speed slows down when the recent errors are high and speeds up when they are low (the average of the last 3 sessions by default).
- A new logo, and a polished user interface.

## 1.9.3

- The audio on Windows is played through P/Invoke.

## 1.9.2

- Character sets for `.` and `,`, and extended characters.
- Fix: the superencode helper script.

## 1.9.1

- Fix: the diff of the sent and the received text.

## 1.9.0

- Custom text: a text of your own, sent verbatim instead of the random groups.
- The revealed text is in lower case.
- The superencode helper script (`scripts/superencode.js`) turns a text into practice text (re-encoding, irregular columnar transposition).

## 1.8.2

- Help → Check for updates.
- Fix: the practice of the confusions.

## 1.8.1

- The window sizes are saved.

## 1.8.0

- Analysis: the trends of the saved sessions (speed, error rate and threshold), and the confusions — the characters you mix up, weighted by age (half-life, 1 day by default), as a matrix, with a character set to practice them.
- Fix: the alignment of the sent and the received text.

## 1.7.1

- Better noise, expressed as SNR, and a nicer user interface.

## 1.7.0

- The noise settings are saved.

## 1.6.1

- Better Farnsworth timing.

## 1.6.0

- A new look without rounded corners, a font family setting, window sizing, the audio peak filter after the AGC, and better defaults.

## 1.5.0

- A font size setting for the received text.
- An option to reveal the sent text automatically after the session.

## 1.4.3

- New default settings.

## 1.4.2

- Fix: when the speeds are locked, the average speed follows the character speed.

## 1.4.1

- Fix: the configuration.

## 1.4.0

- "Do not show again" for the dialog after saving a result.
- Autofill.

## 1.3.3

- The maximum speed is 50 WPM.
- Fix: the RPM package.

## 1.3.2

- A result can not be saved twice.

## 1.3.1

- Fix: the default settings (`appsettings.json`).
- An RPM package (Rocky Linux / RHEL / Fedora) joins the installers.

## 1.3.0

- Koch method character sets, numbered as in LCWO.
- The text wraps.
- Fix: the length corrector of the timing.

## 1.2.1

- The info dialog is modal, and the button colors are fixed.

## 1.2.0

- The practice results are saved (SQLite), and can be reviewed later.
- An application icon.

## 1.1.0

- An error threshold: a session is successful when its error rate stays below it.
- `vvv=` and `<ar>` around the practice, and the controls are disabled while practising.
- A refreshed user interface.

## 1.0.0

The first release: random five-character groups played as Morse code with Farnsworth timing, a settings window (speeds, frequency, volume, duration, character set), and a results window comparing the sent and the received text (Levenshtein distance, colored diff). Installers for Windows and Debian/Ubuntu.
