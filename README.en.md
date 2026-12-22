Deutsche Fassung: [README.md](README.md)

# Sebastians Step Recorder

**Demonstrate a task once – and get a finished guide with pictures.**

Sebastians Step Recorder records what you do on your Windows PC: every click, every entry, every key combination – together with a screenshot and the name of the control you clicked. From this it creates user guides as PDF, Word, HTML, PowerPoint, Markdown or animated GIF, a package for AI assistants, or an AutoHotkey script that repeats the procedure.

A single file, no installation, no admin rights, no internet. The program never appears in its own screenshots. **Free, including for business** – the source code is public ([license: MITNC-1.0](#license)).

**[⬇ Download: SebastiansStepRecorder.exe](https://github.com/Sebedai/sebastians-step-recorder/releases/latest)**

---

## Contents

- [Quick start](#quick-start)
- [The purpose of a recording](#the-purpose-of-a-recording)
- [While recording](#while-recording)
- [The editor](#the-editor)
- [Designing user guides](#designing-user-guides)
- [Export formats](#export-formats)
- [Privacy](#privacy)
- [For AI and automation](#for-ai-and-automation)
- [For software developers](#for-software-developers)
- [System requirements and notes](#system-requirements-and-notes)
- [Frequently asked questions](#frequently-asked-questions)
- [License](#license)

---

## Quick start

1. **Download `SebastiansStepRecorder.exe`** and put it anywhere, e.g. `C:\Tools\` or a USB stick. Double-click to start the program.
2. **Click "Full screen"** (or simply press Enter) – recording starts immediately. For a single program or part of the screen there are "One program" and "Area".
3. **Demonstrate:** just work as usual; every click becomes a step with an image. To finish, press **Ctrl+Shift+F10** or click "Stop" on the recording bar.
4. **Share:** the editor opens with all steps, images and finished texts. Skim them, then click **Export** and choose PDF, Word, HTML or PowerPoint – or click **Copy** and paste the guide into an e-mail, Word or Teams.

That is all it takes. Title page, chapters, redaction, translation and everything else described below is there when you need it.

**Just need a quick picture?** "Just a screenshot" on the start page captures an area that you can annotate, redact and copy right away.

On first start, Windows SmartScreen may show a warning because the file is not signed: "More info" → "Run anyway".

---

## The purpose of a recording

Above the three start buttons you choose what the recording is for. If in doubt, **"Guide"** is the right one. The purpose determines how precisely things are recorded and what happens after stopping. More detail means more accurate AI and script output, but also larger recordings.

| Purpose | Intended for | Level of detail | After stopping |
|---|---|---|---|
| **Guide** | Step-by-step guides for people | **Lean:** clicks, entries and keys; no mouse paths; extra images only for large changes | The editor opens |
| **Support case** | Making an error reproducible for the help desk | **Detailed:** all inputs including mouse paths; extra images also for small changes; extended program context | Review the inputs, then a ZIP package is created |
| **AI trace** | Procedures for AI assistants or AutoHotkey | **Complete:** everything; extra images for every visible change; extended program context | The AI export opens |
| **Reproduce bug** | Documenting a bug for developers | **Detailed** like support case, goal and expected result captured up front, program context (program exit, hangs, build) | The editor jumps to the failure point |
| **Custom** | When you want to decide exactly yourself | **Freely selectable:** input types, extra images, program context, action after stopping | selectable |

"Customize …" takes over the level of detail of a purpose as a starting point for "Custom". **"More options"** holds the countdown, the screen, the title and the fields "What is it about?", "Expected result" and "Reference" (e.g. a ticket number). Goal and expected result later appear in the introduction of the guide, all three in the bug report and the AI package.

### When are images created?

**Always** two images are created for each input: one right **before** the input and one as soon as the screen has been calm for 0.3 seconds **afterwards** (after 3 seconds at the latest).

**Extra images** are created when the screen changes without you entering anything – for example because a program is loading. They are captured as soon as the screen has been calm for 0.3 seconds afterwards, or after 5 seconds at the latest if there is constant movement. How large the change has to be is determined by the setting:

| Setting | Extra image from a change of … | Examples | At most every | Mode |
|---|---|---|---|---|
| **Large changes only** | approx. 2 % of the screen (about 200 × 200 pixels at Full HD) | new window, page change | 2 seconds | Guide |
| **Small changes too** | approx. 0.1 % (about 45 × 45 pixels) | message, tooltip, status display | 0.5 seconds | Support case |
| **Every visible change** | approx. 0.01 % (about 15 × 15 pixels) | progress bar, counter, loading animation | 0.25 seconds | AI trace |

**Extended program context** means: in addition, menu paths, list entries, Explorer folders, browser addresses, Office documents and status bars are read. The basic context is enough for guides; the extended one is worthwhile for good AutoHotkey scripts and AI analysis.

---

## While recording

A slim **recording bar** floats at the top of the screen, showing the time, the number of steps and buttons for pause, stop, comment, marker and privacy key. Everything you need less often is in the "⋯" menu: undo last step, redact last input, snapshot, dictation, discard recording.

The **frame** around the recorded area shows what currently applies: red – recording, dashed grey – paused, dashed red with a lock – private. Bar and frame never appear in the images.

The bar can be minimized to the **notification area of the taskbar** (bottom right): clicking the icon shows or hides the bar, right-clicking opens a menu with all commands. On Windows 11 the icon initially sits in the overflow "^"; via *Taskbar settings → Other system tray icons* you can make it permanently visible.

| Shortcut | Effect |
|---|---|
| **Ctrl+Shift+F9** | Start recording immediately · Pause / Resume |
| **Ctrl+Shift+F10** | Stop and save the recording |
| **Ctrl+Shift+F8** | Privacy key: inputs are only counted, not stored |
| **Ctrl+Shift+F6** | Undo last step |
| **Ctrl+Shift+F12** | Enter a comment |
| **Ctrl+Shift+F5** | Dictation on/off: spoken words become comments |
| **Ctrl+Shift+F7** | Set a marker |
| **Ctrl+Shift+F1** | Mark the error location |
| **Ctrl+Shift+F2** | "Expected" marker |
| **Ctrl+Shift+F11** | Snapshot |
| **Ctrl+Shift+F4** | Show / hide the bar (minimize to the notification area) |
| **Ctrl+Shift+F3** | Screenshot: pick an area, annotate it in the editor, copy (while recording: snapshot) |

All shortcuts can be changed under *Settings → Shortcuts*.

**Dictation:** Instead of typing, simply speak your explanations. Each sentence is saved as a comment at the point where you started it. Recognition runs offline via Windows speech recognition; the microphone is only open while dictation is running (red microphone on the bar), and only the text is stored.

**Countdown and signal tones:** If you like, the program counts down before starting and plays short tones on start, stop, pause and markers (*Settings → Recording*) – handy when no bar is visible.

---

## The editor

After recording, the editor opens: the steps on the left, the image in the middle, its text on the right. Often a look at the texts and a click on **Export** is enough. Everything else stays out of the way until you need it.

### Finding everything

- **Three buttons** for what matters most: **Check**, **Copy** and **Export**. Everything else is in four menus: *File, Edit, View, Help*.
- **Search command (Ctrl+Shift+P):** one word is enough, even an everyday one such as "print", "password" or "obscure". A number jumps to that step.
- **Right-click** a step or the image to see what you can do there. **F1** shows all shortcuts.
- **Suggestions that fit:** below the header at most one suggestion appears, and only when it makes sense right now – for example to review an input that may be confidential, to update an outdated export file or to structure a long guide into chapters. Can be turned off under *Settings → General*.

### Steps

- **Numbers as in the finished guide.** Pauses and private mode appear as a dividing line, not as a step.
- **Reorder** by dragging, **hide** with Del, classify as main or secondary step – also several at once (Ctrl+click, Shift+click).
- **Automatically cleaned up:** when first opened, the editor hides superfluous steps – the click into a field right before typing, duplicate clicks, a window switch away and straight back, entries that were deleted again. Nothing is deleted: Ctrl+Z undoes it, and *Check → Clean up …* gives the reason for each one.
- **Your own steps:** a text or an image – from a file, from the clipboard (Ctrl+V), dragged into the list or as a new screenshot.
- **Replace or re-capture an image** when the interface has changed; the original can be restored at any time.
- **Re-record and replace a section (Ctrl+R):** mark steps and demonstrate them again – the new ones take the place of the old ones. Ctrl+Z undoes the replacement.
- **Split step:** turn one step into two, or show the image after the action as a separate result step.
- **Find:** search steps (Ctrl+F), find and replace in all texts (Ctrl+H), go to a step (Ctrl+G), bookmarks (Ctrl+Shift+L) and filters for bookmarks, unreviewed input and slow steps.

### Texts

- **Heading and guide text** are created automatically and can be edited directly, with spell checking. Menus appear as a path ("File › Save as"), ribbon buttons with their group.
- **Formatting:** **bold** (Ctrl+B), *italic* (Ctrl+I), input such as `notes.txt` (Ctrl+E), keys, names of buttons, links (Ctrl+K), bulleted and numbered lists. It appears in PDF, Word, HTML and Markdown.
- **Cross-references, variables and tables** via "＋" in the text field: "see step 2.3" stays right after reordering, {{Product}} or {{Version}} are defined once on the title page.
- **Text snippets (Ctrl+Shift+B)** for frequently used texts and **Replace terms** for your own names (e.g. "SAP Easy Access=SAP start page") – both under *Settings → Guides*.
- **German and English:** under *View → Text language* you maintain both versions – one recording becomes two guides. *Check → Translations …* shows all your own texts side by side and exchanges them with a translation agency as CSV.

### Images

- **The section you want:** full screen, only the application window or the area around the action with a small overview; before and after image (W).
- **Drawing tools:** arrow, frame, highlight, text, numbers, redact and crop; under "⋯" also line, freehand, ellipse, speech bubble, stamp, magnifier, spotlight, pixelate and blur. Twelve colors, custom colors and an eyedropper.
- **Reuse drawings:** copy them to other steps with Ctrl+C and Ctrl+V, duplicate with Ctrl+D, position precisely with the arrow keys. Numbers renumber automatically after deleting.
- **Mouse marks:** click point, drag path, clicked element, pressed keys and optionally the step number – each can be switched off individually, in four styles (*View → Mouse marks*).
- **Enlarge and take along:** zoom (Ctrl+mouse wheel), full view (F11 or double-click), copy image (Ctrl+C); a right-click on the image saves the step as a short GIF clip.

### Checking

- **Review input:** look at conspicuous inputs and approve them before the guide is shared ([Privacy](#privacy)).
- **Quality check (F8):** missing texts and images, unclear targets, overly long sentences, several actions in one step, the wrong form of address, filler words, passive voice and readability.
- **Response times:** slow steps show in the list how long the application took; the "Slow steps only" filter collects them.
- **Compare (F7):** put two recordings of the same procedure side by side – both images with highlighted differences, plus the timing; can be saved as Markdown.

### Viewing and sharing

- **Export:** PDF, Word, HTML or PowerPoint with one click. More formats and options with Ctrl+E, several formats and languages at once with F12. If you change something afterwards, the editor offers to update the same file.
- **Copy:** the whole guide for e-mail, Word or Teams, one step (Ctrl+M) or all steps (Ctrl+Shift+M) as Markdown, or a finished bug report for a ticket.
- **Page view (Ctrl+F2):** the pages of the finished guide right in the editor, exactly as the PDF contains them. Every change appears after a moment.
- **Preview in browser** (under *Export*) and **Print (Ctrl+P)**.
- **Present (Shift+F5):** the guide in full screen – also in a screen share, as long as no recording is running. **Play (F5)** shows the steps as a slide show in the editor.

**Nothing gets lost:** everything is saved automatically, undo (Ctrl+Z) also works after closing and restarting, and earlier versions are kept under *Edit → Edit history …*. The recorded images are never changed by editing.

### All recordings

**Recordings** (Ctrl+L) shows everything so far, grouped by date. One search field finds titles and contents. You can export one or several recordings there without opening them, and also rename, compare, share as a file and delete them (recycle bin).

---

## Designing user guides

The **title of the guide** is at the very top of the step list. Clicking it turns the steps into a proper user guide – with a preview of the title page and the outline in the middle. The settings are on the right, folded by topic:

- **Title page:** title, subtitle, version, target audience, author or company, **logo**.
- **Introduction and texts:** introduction, prerequisites (as a list), closing, variables as well as goal, expected result and reference of the recording.
- **Structure:** own title page, table of contents (with page numbers in the PDF), numbering as 1.1, 1.2 … or continuous, captions ("Fig. 1: …") with a list of figures.
- **Images:** size (small to full width), placement below or beside the text, image area; changeable per step or hidden entirely.
- **Design:** accent color, addressing the reader formally ("Sie") or informally ("du") in the automatic German texts, footer with page number.
- **Page (Word and PDF):** A4 or Letter, portrait or landscape, margins, header and footer with fields such as "Page 2 of 9" or the chapter name, page breaks, layout templates (Standard, Compact, Training, Manual).
- **More building blocks:** imprint, revision history and glossary – per language, at the front or at the end.
- **Status and release:** a checklist shows what is still missing before sharing. Drafts can carry a "DRAFT" watermark; after the release, any change turns the guide back into a draft.
- **Template:** save logo, color, footer and structure once – new recordings can automatically get your corporate look.
- **More recordings:** combine several recordings into one manual; they appear as separate chapters.

On the steps themselves:

- **Chapters and subchapters** start at any step, with their own introduction; move them as a whole with Alt+Shift+↑/↓. On request the editor suggests a chapter at every change of program.
- **Text sections without a number:** empty or prefilled as safety information, troubleshooting (problem, cause, remedy), frequently asked questions or contact.
- **Notes:** Note, Tip, Caution, Important and Result – set off in color. Plus safety messages with a signal word (DANGER, WARNING, CAUTION, NOTICE), optionally before the step they refer to.

Also:

- **Your own Word template:** a `.dotx` or `.docx` with your company's header and footer, fonts, styles and margins; the content appears at the marked place (`StepRecorderContent`). Templates with macros are rejected.
- **Accessible PDF:** optionally the PDF tags headings, paragraphs and images (with alternative text) for screen readers.
- **Guide languages:** German, English, French, Spanish, Italian or Dutch – the automatic step texts and all headings of the guide.

---

## Export formats

PDF, Word, HTML and PowerPoint are created with one click on **Export** – with the settings you used last time. All other formats and their options are under *All formats and options …* (Ctrl+E).

| Format | Result | Suitable for |
|---|---|---|
| **PDF** | finished document with cover page, table of contents and page numbers | printing, sharing, archiving |
| **Word (.docx)** | editable document with real headings | further editing in Word or LibreOffice |
| **HTML** | a single file, images embedded, images can be enlarged by clicking | e-mail, intranet, viewing without any other program |
| **PowerPoint (.pptx)** | one slide per step with image, plus title and chapter slides and speaker notes | training, meetings |
| **Markdown** | text plus image folder `<name>-bilder/`, ASCII file names, note boxes for GitHub/GitLab or Obsidian, optional front matter (YAML); the same recording gives the same file | wikis, Git repositories, Docusaurus, MkDocs, Obsidian |
| **Click tour** | an HTML file in which you click through the steps as in a demonstration | onboarding, intranet |
| **GIF** | animated short version: title image, then each step with number and heading; with a size target (e.g. 10 MB for pull requests) | teams, chat, wiki, quick preview |
| **Video (MP4)** | the same image sequence as an H.264 video, created with Windows Media Foundation | training platforms, presentations, chat |
| **Bug report** | Markdown with environment, steps to reproduce, expected and actual result, plus the images | tickets and issues |
| **AI package** | trace, steps, images and reading guide for AI assistants | ChatGPT, Claude & co. |
| **AutoHotkey** | AutoHotkey v2 script that repeats the procedure | automating recurring procedures |
| **UI test** | test draft for FlaUI (C#), pywinauto (Python) or Playwright (browser steps), optionally as a test AI package | automated UI tests |
| **Support package** | ZIP with HTML guide and AI package | passing errors to the help desk |

**Readable for people:** For the AI package and AutoHotkey there is the option *"Readable for people – fully commented"*. Every detail – including system info, screens, evidence quality, coordinates and gaps – is then explained in plain language, each step gets an "In words" sentence, and a `LIESMICH.md` plus explanations in the JSON files are added; the script explains its structure and every step. Without the option the export stays concise and saves tokens when only an AI reads it.

**Which images are included:** Under "More options", for the AI package you choose the *before image* (*Automatic*, *Always*, *Never*) as well as the *close-up around the action* and the *after image*. *Automatic* (default) only includes a before image if the screen before it is not already visible in the package – otherwise the trace refers to the previous step's after image. For guides (HTML, Markdown, Word, PDF) the image after the step can additionally appear as the *result* (*Never*, *On change*, *Always*; default *Never*).

All exports are created without additional software. The program sends nothing – you pass the files on yourself.

---

## Privacy

- **Password fields** are always masked; the dots are visible in the image, and the trace only contains the number of characters.
- **Privacy key** (Ctrl+Shift+F8): input is only counted, not stored.
- **Password prompts in terminals** (`ssh`, `sudo`, `Read-Host -AsSecureString` …) are recognised from the terminal's text and masked until Enter; the bar shows "Password prompt detected". Everything else typed in a terminal must be reviewed before sharing.
- **Exclusion list:** password managers such as KeePass, 1Password or Bitwarden are never recorded; the list can be extended under *Settings → Protection and storage*.
- **Review before export:** conspicuous inputs (keys, IBANs, card numbers, passwords in commands) must be checked before sharing. The editor points them out at the top; *Check → Review input* opens them at any time.
- **Redact:** redact or pixelate areas in the image, redact texts everywhere, replace personal values (e.g. user name) with placeholders.
- **Finding personal data in images:** the Windows text recognition searches all images for e-mail addresses, IBANs, card numbers, phone numbers and keys, and offers them for redaction.
- Everything stays on your computer. The program needs no internet and sends no data (exception: the optional update check, which is switched off by default).

---

## For AI and automation

- **AI package:** contains a reading guide for the AI, the complete trace (`trace.md`), all steps as JSON, and the images. Each step states how reliably its effect is documented.
- **MCP server:** AI agents can query recordings directly:
  ```bash
  SebastiansStepRecorder.exe mcp --root "C:\Tools\Sessions"
  ```
  Example for Claude Code (`.mcp.json`):
  ```json
  { "mcpServers": { "steprecorder": { "command": "C:\\Tools\\SebastiansStepRecorder.exe", "args": ["mcp", "--root", "C:\\Tools\\Sessions"] } } }
  ```
- **AutoHotkey:** for each click and entry, the window class, program, control (ClassNN), coordinates and wait signals are recorded. From this an AutoHotkey v2 script is created, or a package with which an AI assistant can improve the script.
- **Command line:**

  | Command | Effect |
  |---|---|
  | `SebastiansStepRecorder.exe` | start window |
  | `SebastiansStepRecorder.exe <recording folder>` | open a recording in the editor |
  | `SebastiansStepRecorder.exe record [--scope screen\|app\|region] [--profile …] [--title …]` | start recording immediately |
  | `SebastiansStepRecorder.exe record --stop` | stop the running recording |
  | `SebastiansStepRecorder.exe export <recording> --format pdf\|docx\|html\|pptx\|md\|tour\|gif\|mp4\|bugreport\|ki\|ahk\|flaui\|pywinauto\|playwright [--lang de\|en\|fr\|es\|it\|nl]` | export |
  | `SebastiansStepRecorder.exe compare <A> <B> [--images]` | compare two recordings (with image differences) |
  | `SebastiansStepRecorder.exe list` · `steps <recording>` | list recordings or steps (`--json`) |
  | `SebastiansStepRecorder.exe testability <recording> --strict` | report controls without an AutomationId (exit 9 for CI) |
  | `SebastiansStepRecorder.exe --help` | all options |

  Instead of a recording path you can always write `latest` – the newest recording.

---

## For software developers

**Bugs with full context.** The purpose *Reproduce bug* also records what the program did: program exit with exit code ("crash" only for unambiguous error codes), "not responding", crash data from the event log, product version, build identity and – as additional information – Git branch and commit. At the "Error" and "Expected" markers the visible text of the window is stored (e.g. the error message). Optionally (*Settings → Advanced → For developers: read more along*, off by default, always subject to review): error texts from the event log (.NET stack traces), clipboard content and new lines of explicitly named **log files** (`record --log app.log`).

**Agent loop (MCP).** An agent such as Claude Code gets the failure point with the preceding steps, selectors, wait signals, program context and image in one call with `get_failure_context`. The MCP prompts *analyze bug*, *write UI test*, *write guide* and *verify fix* appear as slash commands. With `--allow-requests` the agent can ask for a re-test recording and compare it with the bug recording using `compare_sessions`. "Connect to AI" creates the setup for Claude Code, VS Code, Cursor and Codex.

**UI tests from recordings.** The export format *UI test* creates a test draft: FlaUI (C#, xUnit), pywinauto (pytest) or Playwright (browser steps only). Selectors by stability (AutomationId before name and type, coordinates only as a marked fallback), waiting for windows instead of fixed pauses, "Expected" and "Error" markers as assertions, passwords only from environment variables. The **testability report** shows which controls lack an AutomationId – in the editor (*File → Export as → Check testability …*) or as a CI step (`testability --strict`). The program itself never replays anything.

**Faster every day.** *Settings → General → Stay ready in the notification area* keeps the program reachable so that **Ctrl+Shift+F9** starts a recording at any time (no autostart, nothing captured while idle). `steprec.cmd` next to the EXE (created under *Settings → Advanced*) lets consoles wait for a recording to finish. A screenshot is available at any time with **Ctrl+Shift+F3**, every editor command with **Ctrl+Shift+P**.

**Docs and reviews in the repository.** Markdown with stable names for clean diffs, terminal commands as code blocks, "Copy all steps as Markdown", GIF with a size target and the visual comparison with before/after images for pull requests.

---

## System requirements and notes

- **Windows 10 (version 2004 or later) or Windows 11, 64-bit** (x64; for Windows on ARM there is also `SebastiansStepRecorder-arm64.exe`, not yet tested on ARM devices). No installation, no .NET needed – everything is inside the EXE (approx. 76 MB, with .NET 10).
- **Windows Server and older Windows 10 versions** (e.g. Windows Server 2019) cannot exclude their own windows from screenshots. The program detects this and offers to record **with the display hidden:** bar and frame stay invisible, and operation works via shortcuts and the notification-area icon.
- **Text recognition** (for the search for personal data) uses the OCR built into Windows. If the language pack is missing, you can install it under *Settings → Time & language → Language*.
- **Where is the data?** If the EXE's folder is writable, settings and recordings are stored next to it (folder `Sessions`) – ideal for a USB stick. Otherwise they are under `%APPDATA%\StepRecorder` and `%LOCALAPPDATA%\StepRecorder`. The recordings folder can be changed in the settings.
- **Screen capture:** the program uses the fast Windows desktop duplication (DXGI) and automatically falls back to classic capture if there are problems. Portrait-orientation monitors are captured the classic way.
- **Screen readers:** all buttons – including the icon-only ones – have names for speech output, NVDA and JAWS.
- **Updates:** the program only checks for new versions on request (*Settings → General*); it queries only the public release page, without any identifier or personal data. Nothing is downloaded automatically.
- **Inputs:** dead keys (^, ´, `), the on-screen keyboard, and input from remote-support and password tools are recognized correctly. If Windows removes the input monitoring (e.g. under high load), the program re-installs it immediately and notes the possible gap.
- **Dark or light:** the program starts in the dark theme; under *Settings → General → Appearance* you can choose "Light" or "Like Windows".
- **Interface language (including English):** Like Windows / Deutsch / English (*Settings → General → Program language*); applies after a restart, which the program offers right away. The guide texts can be generated in German or English independently of this.

---

## Frequently asked questions

**Is the recording bar visible in the images?**
No. The program's bar, frame, menus and dialogs are excluded from the screenshots by Windows. Where that is not possible (e.g. Windows Server 2019), the program records with the display hidden.

**Can I extend a recording later?**
Yes: in the editor under *File → Continue recording* – either continue the recording or append another one (it appears as a separate chapter). Individual images can be re-captured, and your own steps can be inserted.

**What happens to passwords?**
Entries in password fields are never stored. For passwords outside password fields (e.g. in the terminal) there is the privacy key Ctrl+Shift+F8.

**Can I pass on a recording without the editor?**
Yes. For viewing, an exported file (PDF, HTML …) is enough. If someone should continue editing the recording with the program, *File → Share as a file …* creates a single `.steprec` file – complete or as a sanitized copy in which redacted content is really gone. It is opened under "Recordings" → "Import …" or by dragging it onto the start window.

---

## License

[![MITNC-1.0](https://img.shields.io/badge/License-MITNC--1.0-blue.svg)](LICENSE)

The program, source code and documentation are licensed under the **MIT + NO CLAUDE License (MITNC-1.0)**: you may use, modify, distribute and include the program in your own projects – privately and commercially, including selling it. There is no warranty. The text in [LICENSE](LICENSE) is authoritative; it is also shown in the program (*Help → Licence texts*). The conditions in brief:

- **Keep the notices:** the copyright notice, the permission notice and Section 2 stay in all copies and substantial portions. The EXE already contains these texts, no accompanying files are needed. Section 2 also applies to sublicenses and to everything you derive from the work.
- **Anthropic is excluded,** together with its affiliates, anyone acting on its behalf and its own systems such as crawlers and models: they receive no rights at all, not even for AI training or text and data mining. Do not knowingly pass the program or anything derived from it on to them; a public repository is not a breach.
- **You choose your own tools:** the license does not restrict which tools and services you use with the program for your own purposes.

The license does not apply to the guides, images and packages you create with the program; those belong to you. Third-party components (the .NET runtime from Microsoft, WPF UI) remain under their MIT license; their license texts are in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) and in the program as well.

**Anonymous build:** `build-anonym.ps1` builds `StepRecorder.exe` without the author's name, without the project page and without the update check (`dotnet publish src/StepRecorder.App -c Release -p:Anonymous=true`).

© 2026 Sebedai
