using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using StepRecorder.Data;
using StepRecorder.Export;
using StepRecorder.ReadLayer;
using StepRecorder.Settings;

namespace StepRecorder.App.Ui;

/// <summary>
/// Menüs des Editors: Menüleiste (Datei · Bearbeiten · Ansicht · Hilfe), Befehlsknöpfe
/// und Rechtsklick-Menüs. Namen, Kürzel und Aktionen kommen aus der Befehlstabelle (<see cref="BuildCommands"/>),
/// die Symbole aus <see cref="Glyphs"/> – jeder Befehl heißt überall gleich.
/// </summary>
sealed partial class ViewerWindow
{
    RadioButton[] _langBtns = null!;
    Menu? _menuBar;

    static readonly Dictionary<string, string> Glyphs = new()
    {
        ["pageView"] = Theme.IDoc, ["print"] = Theme.IPrint, ["newRecording"] = Theme.IRecord, ["open"] = Theme.IOpen, ["library"] = Theme.IHistory, ["rename"] = Theme.IEdit, ["preview"] = Theme.IEye, ["export"] = Theme.IExport,
        ["support"] = Theme.IWrench, ["continueRec"] = Theme.IRecord, ["append"] = Theme.IAdd, ["pack"] = Theme.ISave, ["showFolder"] = Theme.IFolder, ["aiConnect"] = Theme.IRobot,
        ["settings"] = Theme.ISettings, ["close"] = Theme.IClose, ["undo"] = Theme.IUndo, ["redo"] = Theme.IRedo, ["history"] = Theme.IHistory, ["copyImage"] = Theme.ICopy,
        ["copyGuide"] = Theme.IDoc, ["find"] = Theme.ISearch, ["editText"] = Theme.IEdit, ["comment"] = Theme.IComment, ["chapter"] = Theme.IDoc, ["hide"] = Theme.IHide,
        ["moveUp"] = Theme.IArrowUp, ["moveDown"] = Theme.IArrowDown, ["insertStep"] = Theme.IText, ["insertFile"] = Theme.IOpen, ["insertClip"] = Theme.ICopy, ["insertShot"] = Theme.ICamera,
        ["deleteInserted"] = Theme.IDelete, ["toolSelect"] = Theme.IPointer, ["toolArrow"] = Theme.IArrow, ["toolRect"] = Theme.IRect, ["toolHighlight"] = Theme.IHighlight,
        ["toolText"] = Theme.IText, ["toolRedact"] = Theme.IRedact, ["toolPixelate"] = Theme.IPixelate, ["toolCrop"] = Theme.ICrop, ["replaceShot"] = Theme.ICamera,
        ["replaceFile"] = Theme.IOpen, ["replaceClip"] = Theme.ICopy, ["restoreImage"] = Theme.IUndo, ["deleteMark"] = Theme.IDelete, ["saveImage"] = Theme.ISave,
        ["beforeAfter"] = Theme.ICompare, ["stepMarks"] = Theme.IMouse, ["play"] = Theme.IPlay, ["lightbox"] = Theme.IFullScreen, ["zoomIn"] = Theme.IZoomIn, ["zoomOut"] = Theme.IZoomOut,
        ["zoomFit"] = Theme.IFit, ["zoom100"] = Theme.IActual, ["review"] = Theme.IChecklist, ["quality"] = Theme.ICheck, ["piiScan"] = Theme.ISearch, ["redactStep"] = Theme.IShield,
        ["overview"] = Theme.IInfo, ["finalRedact"] = Theme.IWarn, ["shortcuts"] = Theme.IKeyboard, ["palette"] = Theme.ISearch, ["help"] = Theme.IHelp, ["prev"] = Theme.IPrev, ["next"] = Theme.INext,
        ["compare"] = Theme.ICompare, ["bookmark"] = Theme.IStar, ["snippet"] = Theme.ISnippet,
    };

    /// <summary>Symbol eines Befehls (auch für die Befehlssuche).</summary>
    internal static string? GlyphOf(string id) => Glyphs.GetValueOrDefault(id) ?? id switch
    {
        _ when id.StartsWith("export:", StringComparison.Ordinal) => Theme.IExport, "testability" => Theme.IChecklist,
        "export" or "publish" or "repeatExport" => Theme.IExport, "present" => Theme.IMonitor, "copyText" or "copyImageText" or "copyOriginal" or "copyMarkdown" or "copyAllMarkdown" or "copyBugReport" or "copyMark" or "dupMark" => Theme.ICopy,
        "rerecord" => Theme.IRecord, "redactText" or "toolBlur" => Theme.IShield, "cleanup" => Theme.IChecklist, "translations" => Theme.IGlobe, "suggestChapters" => Theme.IDoc, "clearDrawings" => Theme.IDelete, _ => null
    };

    /// <summary>Anzeige-Kürzel: aus der Tabelle; Zoom wird vom Bildbereich selbst behandelt.</summary>
    string? GestureOf(string id)
    {
        var c = Cmd(id);
        if (c.Gesture.Length > 0) return c.Gesture;
        return id switch { "zoomIn" => Loc.Keys("Ctrl+Plus"), "zoomOut" => Loc.Keys("Ctrl+Minus"), "zoomFit" => Loc.Keys("Ctrl+0"), "zoom100" => Loc.Keys("Ctrl+1"), _ => null };
    }

    void Run(string id) => Run(Cmd(id));

    /// <summary>Befehl ausführen. Ändernde melden sich bei schreibgeschützten Aufnahmen gleich – nicht erst, wenn ein Dialog ausgefüllt ist.</summary>
    void Run(ViewerCmd c)
    {
        if (c.Edits && c.Id != "toolSelect" && Locked()) return;
        try { c.Run(); } catch (Exception ex) { UiApp.ShowError(ex); }
    }

    static string Trim(string label) => label.EndsWith(" …") ? label[..^2] : label;

    /// <summary>Tooltip „Name (Kürzel)“.</summary>
    string TipOf(string id) => GestureOf(id) is { } g ? $"{Trim(Cmd(id).Label)} ({g})" : Trim(Cmd(id).Label);

    /// <summary>Menüeintrag zu einem Befehl; <paramref name="label"/> ersetzt den Namen (z. B. „Einblenden“ statt „Ausblenden“).</summary>
    MenuItem Item(string id, string? label = null, bool enabled = true)
    {
        var mi = U.Mi(label ?? Cmd(id).Label, GestureOf(id), () => Run(id), Glyphs.GetValueOrDefault(id));
        mi.IsEnabled = enabled;
        return mi;
    }

    /// <summary>Untermenü mit Symbol.</summary>
    static MenuItem Sub(string label, string? glyph, params object[] items)
    {
        var mi = U.Mi(label, null, null, glyph);
        foreach (var it in items) if (it != null) mi.Items.Add(it);
        return mi;
    }

    static MenuItem Check(string label, bool on, Action a, string? gesture = null)
    {
        var mi = U.Mi(label, gesture, a);
        mi.IsCheckable = true; mi.IsChecked = on; mi.Icon = null;   // Häkchen steht in der Symbolspalte
        return mi;
    }

    static Separator Sep() => new();

    /// <summary>Menü an einem Bedienelement öffnen (Knopf „⋯“, Rechtsklick).</summary>
    static ContextMenu OpenMenu(FrameworkElement owner, IEnumerable<object> items, PlacementMode placement = PlacementMode.Bottom)
    {
        var m = U.MenuScope(new ContextMenu { PlacementTarget = owner, Placement = placement });
        foreach (var it in items)
        {
            // keine doppelten oder abschließenden Trennlinien, wenn zwischen zwei Gruppen nichts zu zeigen war
            if (it is Separator && (m.Items.Count == 0 || m.Items[^1] is Separator)) continue;
            m.Items.Add(it);
        }
        if (m.Items.Count > 0 && m.Items[^1] is Separator) m.Items.RemoveAt(m.Items.Count - 1);
        U.Open(m);
        return m;
    }

    // =====================================================================================
    // Menüleiste
    // =====================================================================================

    Menu BuildMenuBar()
    {
        var bar = _menuBar = new Menu { VerticalAlignment = VerticalAlignment.Center, Background = System.Windows.Media.Brushes.Transparent };
        void Top(string header, Func<List<object>> items)
        {
            var top = new MenuItem { Header = header };
            top.Items.Add(new MenuItem { Header = "…" });   // Platzhalter, damit sich das Menü öffnen lässt
            top.SubmenuOpened += (_, e) =>
            {
                if (!ReferenceEquals(e.OriginalSource, top)) return;
                InlineCommit();
                top.Items.Clear();
                foreach (var it in items()) top.Items.Add(it);
            };
            bar.Items.Add(top);
        }
        Top(Loc.L("_Datei", "_File"), FileMenu);
        Top(Loc.L("_Bearbeiten", "_Edit"), EditMenu);
        Top(Loc.L("_Ansicht", "_View"), ViewMenu);
        Top(Loc.L("_Hilfe", "_Help"), () => new() { Item("palette"), Item("shortcuts"), Item("aiConnect"), Sep(), Item("help") });
        return bar;
    }

    List<object> FileMenu()
    {
        var recent = Sub(Loc.L("Zuletzt geöffnet", "Recently opened"), Theme.IHistory);
        foreach (var p in AppSettings.Load().RecentSessions.Where(Session.LooksLikeSession).Where(p => !string.Equals(Path.GetFullPath(p).TrimEnd('\\'), Path.GetFullPath(_path).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)).Take(8))
        {
            string t = Json.ReadObject(Path.Combine(p, "manifest.json"))?.Str("title") is { Length: > 0 } mt ? mt : Path.GetFileName(p);
            string path = p;
            var mi = U.Mi(t, null, () => UiApp.Instance.OpenViewer(path)); mi.ToolTip = p;
            recent.Items.Add(mi);
        }
        if (recent.Items.Count == 0) recent.IsEnabled = false;
        bool ro = _view.Session.ReadOnly;
        var formats = Sub(Loc.L("Exportieren als", "Export as"), null, Item("repeatExport"), Sep());
        string? group = null;
        foreach (var f in ExportDialog.Formats())
        {
            if (group != null && f.Group != group) formats.Items.Add(Sep());
            group = f.Group; formats.Items.Add(Item("export:" + f.Id));
        }
        formats.Items.Add(Item("testability"));
        formats.Items.Add(Sep());
        formats.Items.Add(Item("publish")); formats.Items.Add(Item("preview")); formats.Items.Add(Item("support"));
        // kurz halten (höchstens ~13 Einträge, sonst scrollt das Menü): Verwandtes in Untermenüs
        var more = Sub(Loc.L("Weiter aufnehmen", "Continue recording"), Theme.IRecord, Item("continueRec", enabled: !ro), Item("append", enabled: !ro));
        return new()
        {
            Item("newRecording"), Item("open"), Item("library"), recent, Sep(),
            Item("export"), formats, Item("print"), Item("present"), Sep(),
            Item("rename", enabled: !ro), more, Item("pack", enabled: !ro), Item("showFolder"), Sep(),
            Item("settings"), Item("close"),
        };
    }

    List<object> EditMenu() => new()
    {
        Item("undo", enabled: _undo.Count > 0), Item("redo", enabled: _redo.Count > 0), Item("history"), Sep(),
        Sub(Loc.L("Schritt", "Step"), Theme.IEdit, StepMenuItems().ToArray()), Sub(Loc.L("Bild", "Image"), Theme.ICamera, ImageMenu().ToArray()),
        Sub(Loc.L("Kopieren", "Copy"), Theme.ICopy, CopyMenu().ToArray()), Sub(Loc.L("Prüfen", "Check"), Theme.IChecklist, ReviewMenu().ToArray()), Sep(),
        Item("find"), Item("replace"), Item("gotoStep"),
    };

    /// <summary>Knopf „Kopieren“: zuerst die ganze Anleitung, dann der gewählte Schritt.</summary>
    List<object> CopyMenu() => new()
    {
        Item("copyGuide"), Item("copyAllMarkdown"), Item("copyBugReport"), Sep(),
        Item("copyImageText", enabled: Sel != null), Item("copyImage", enabled: _current != null), Item("copyText", enabled: Sel != null), Item("copyMarkdown", enabled: Sel != null), Item("copyOriginal", enabled: Sel != null),
    };

    /// <summary>Bearbeiten › Schritt: alles, was mit einem Schritt geht.</summary>
    List<object> StepMenuItems()
    {
        var s = Sel;
        bool ro = _view.Session.ReadOnly, edit = s != null && !ro && !SessionView.IsBreak(s);
        return new()
        {
            Item("editText", enabled: edit), Item("comment", enabled: s != null && !ro), Item("snippet", enabled: edit), Sep(),
            Item("bookmark", s?.Bookmarked == true ? Loc.L("Lesezeichen entfernen", "Remove bookmark") : Loc.L("Lesezeichen setzen", "Set bookmark"), edit),
            ImportanceMenu(s, edit),
            Item("chapter", s?.ChapterTitle != null ? Loc.L("Kapitel entfernen", "Remove chapter") : null, edit),
            ChapterSubMenu(edit),
            Item("hide", s?.Hidden == true ? Loc.L("Einblenden", "Show") : Loc.L("Ausblenden", "Hide"), edit),
            Item("moveUp", enabled: edit), Item("moveDown", enabled: edit), Sep(),
            Item("merge", enabled: !ro && _list.SelectedItems.Count > 1), Item("unmerge", enabled: edit), Item("splitStep", enabled: edit), Item("resultStep", enabled: edit), Sep(),
            ReRecordSubMenu(ro), Sep(),
            InsertSubMenu(Loc.L("Schritt einfügen", "Insert step"), !ro), SectionSubMenu(!ro),
            Item("deleteInserted", enabled: !ro && SelSteps.Any(x => x.Manual)),
        };
    }

    MenuItem ImportanceMenu(ViewStep? s, bool edit)
    {
        var sub = Sub(Loc.L("Wichtigkeit", "Importance"), null);
        foreach (var (imp, name) in new[] { ("primary", Loc.L("Hauptschritt", "Main step")), ("secondary", Loc.L("Nebenschritt", "Secondary step")), ("trace", Loc.L("Spur", "Trace")) })
        {
            string target = imp;
            sub.Items.Add(Check(name, s?.Importance == imp, () => BulkEdit(SelSteps.Where(x => !x.Manual), se => se["importance"] = target)));
        }
        sub.Items.Add(Sep());
        sub.Items.Add(Item("moreImportant")); sub.Items.Add(Item("lessImportant"));
        sub.IsEnabled = edit && s?.Manual == false;
        return sub;
    }

    MenuItem InsertSubMenu(string label, bool enabled)
    {
        var sub = Sub(label, Theme.IAdd, InsertItems());
        sub.IsEnabled = enabled;
        return sub;
    }

    MenuItem ReplaceSubMenu(ViewStep? s, bool enabled)
    {
        var sub = Sub(s is { Manual: true, PreFrame: null } ? Loc.L("Bild hinzufügen", "Add image") : Loc.L("Bild ersetzen", "Replace image"), Theme.ICamera, ReplaceItems(null));
        sub.IsEnabled = enabled;
        return sub;
    }

    static readonly (string id, string tool)[] Tools =
    {
        ("toolSelect", "select"), ("toolArrow", "arrow"), ("toolLine", "line"), ("toolFreehand", "freehand"), ("toolRect", "rect"), ("toolEllipse", "ellipse"), ("toolHighlight", "highlight"),
        ("toolText", "text"), ("toolBadge", "badge"), ("toolCallout", "callout"), ("toolStamp", "stamp"), ("toolSpotlight", "spotlight"), ("toolMagnifier", "magnifier"),
        ("toolRedact", "redact"), ("toolPixelate", "pixelate"), ("toolBlur", "blur"),
    };

    List<object> ImageMenu()
    {
        var s = Sel;
        bool img = _current != null, ro = _view.Session.ReadOnly, edit = img && !ro;
        var tools = Sub(Loc.L("Werkzeug", "Tool"), Theme.IPointer);
        foreach (var (id, tool) in Tools)
        {
            var mi = Item(id, enabled: edit);
            if (_tool == tool) mi.Icon = U.Icon(Theme.ICheck, 16, Theme.AccentText);
            tools.Items.Add(mi);
        }
        bool cropped = s != null && _view.CropFor(s) != null;
        return new()
        {
            tools, Sep(),
            Item("toolCrop", enabled: edit), Item("cropRemove", enabled: cropped && !ro), Item("cropAll", enabled: cropped && !ro), Sep(),
            ReplaceSubMenu(s, s != null && !ro), Item("restoreImage", enabled: s?.ImageReplaced == true && !ro), Sep(),
            Item("markTarget", enabled: s != null && !ro), Item("deleteMark", enabled: _selAnn != null && !ro), Item("clearDrawings", enabled: img && !ro && _currentMeta != null && AnnotationsFor(_currentMeta.FrameId).Any()), Sep(),
            Item("saveImage", enabled: img), Item("saveClip", enabled: s != null),
        };
    }

    List<object> ViewMenu()
    {
        var lang = Sub(Loc.L("Textsprache", "Text language"), Theme.IGlobe,
            Check(Loc.L("Deutsch", "German"), _view.Language == "de", () => SetTextLanguage("de")),
            Check(Loc.L("Englisch", "English"), _view.Language == "en", () => SetTextLanguage("en")));
        var zoom = Sub(Loc.L("Zoom", "Zoom"), Theme.IZoomIn, Item("zoomIn"), Item("zoomOut"), Item("zoomFit"), Item("zoom100"));
        return new()
        {
            Check(Loc.L("Seitenansicht", "Page view"), _pageMode, TogglePageMode, GestureOf("pageView")), Item("beforeAfter", enabled: Sel != null && !_pageMode), DisplayMenu(), MarksMenu(), Sep(),
            Sub(Loc.L("Liste filtern", "Filter list"), Theme.IFilter, FilterItems().ToArray()),
            lang, Sep(),
            Item("play", _play.IsEnabled ? Loc.L("Abspielen beenden", "Stop playback") : null), Item("lightbox", enabled: _current != null), zoom, Sep(),
            Item("compare"),
        };
    }

    /// <summary>Welcher Teil des Bildschirms im Editor zu sehen ist (die Ausgabe richtet sich nach „Titelseite und Einleitung“).</summary>
    MenuItem DisplayMenu()
    {
        var sub = Sub(Loc.L("Bildausschnitt", "Image area"), Theme.IMonitor);
        foreach (var (id, name) in new[] { ("screen", Loc.L("Ganzer Bildschirm", "Full screen")), ("window", Loc.L("Anwendungsfenster", "Application window")), ("crop", Loc.L("Bereich um die Aktion", "Area around the action")) })
        {
            string k = id;
            sub.Items.Add(Check(name, _display == k, () => { _display = k; ShowStep(); }));
        }
        return sub;
    }

    /// <summary>Untermenü „Mausmarken“: für alle Schritte je Art, dazu nur dieser Schritt.</summary>
    MenuItem MarksMenu() => Sub(Loc.L("Mausmarken", "Mouse marks"), Theme.IMouse, MarksItems().ToArray());

    List<object> MarksItems()
    {
        var items = new List<object>();
        var head = U.Text(Loc.L("Alle Schritte", "All steps"), Theme.FsCaption, true, Theme.Muted);
        items.Add(new MenuItem { Header = head, IsHitTestVisible = false, Focusable = false });
        var all = _view.MarksFor(null);
        foreach (var (key, label) in MarkKeys) { bool on = MarkOf(all, key); string k = key; items.Add(Check(label, on, () => SetMark(null, k, !on))); }
        items.Add(MarkStyleMenu());
        if (Sel is { } s)
        {
            items.Add(Sep());
            var cur = _view.MarksFor(s);
            items.Add(Item("stepMarks", cur.Any ? Loc.L("Bei diesem Schritt ausblenden", "Hide for this step") : Loc.L("Bei diesem Schritt einblenden", "Show for this step")));
            if (StepMarksEdit(s) != null) items.Add(U.Mi(Loc.L("Schritt wieder wie alle", "Step like all others again"), null, () => Change(e => StepEdit(e, s.Anchor).Remove("auto"), refill: false)));
        }
        return items;
    }

    List<object> ReviewMenu()
    {
        bool ro = _view.Session.ReadOnly;
        var review = Item("review", _view.UnreviewedCount > 0 ? Loc.F("Durchsicht der Eingaben ({0} offen) …", "Review inputs ({0} open) …", _view.UnreviewedCount) : Loc.L("Durchsicht der Eingaben …", "Review inputs …"));
        return new()
        {
            review, Sep(),
            Item("quality"), Item("cleanup", enabled: !ro), Item("overview"), Item("translations"), Sep(),
            Item("piiScan", enabled: !ro), Item("redactText", enabled: !ro), Item("generalize", enabled: !ro), Sep(),
            Item("finalRedact", enabled: !ro),
        };
    }

    // =====================================================================================
    // Rechtsklick in der Schrittliste
    // =====================================================================================

    /// <summary>Menü des gewählten Schritts – am Mauszeiger oder an einem Knopf „⋯“. Angeboten wird nur, was gerade geht.</summary>
    void StepMenu(FrameworkElement? owner = null)
    {
        var s = Sel; if (s == null) return;
        InlineCommit();
        s = Fresh(s);
        OpenMenu(owner ?? _list, _list.SelectedItems.Count > 1 ? ManyStepsMenu(SelSteps) : OneStepMenu(s), owner == null ? PlacementMode.MousePoint : PlacementMode.Bottom);
    }

    List<object> OneStepMenu(ViewStep s)
    {
        bool ro = _view.Session.ReadOnly;
        // Unterbrechung der Aufnahme: steht nicht in der Anleitung – hier lässt sich nur ergänzen, was fehlt
        if (SessionView.IsBreak(s)) return ro ? new() { Item("overview") } : new() { InsertSubMenu(Loc.L("Schritt danach einfügen", "Insert step after"), true), Item("comment"), Sep(), Item("overview") };
        var copy = Sub(Loc.L("Kopieren", "Copy"), Theme.ICopy, Item("copyImageText"), Item("copyImage"), Item("copyText"), Item("copyMarkdown"));
        if (ro) return new() { copy, Item("lightbox"), Item("saveImage") };
        var image = Sub(Loc.L("Bild", "Image"), Theme.ICamera, Item("lightbox"));
        if (s.PreFrame != null || s.PostFrame != null) image.Items.Add(Item("toolCrop"));
        if (_view.CropFor(s) != null) { image.Items.Add(Item("cropRemove")); image.Items.Add(Item("cropAll")); }
        image.Items.Add(Sep());
        image.Items.Add(ReplaceSubMenu(s, true));
        if (s.ImageReplaced) image.Items.Add(Item("restoreImage"));
        var merge = s.Manual ? null : _view.MergeOf(s.Anchor);
        var items = new List<object>
        {
            Item("editText"), Item("comment"), Sep(),
            U.Mi(s.Hidden ? Loc.L("Einblenden", "Show") : Loc.L("Ausblenden", "Hide"), GestureOf("hide"), () => Run("hide"), s.Hidden ? Theme.IEye : Theme.IHide),
            Item("bookmark", s.Bookmarked ? Loc.L("Lesezeichen entfernen", "Remove bookmark") : Loc.L("Lesezeichen setzen", "Set bookmark")),
            Item("chapter", s.ChapterTitle != null ? Loc.L("Kapitel entfernen", "Remove chapter") : null),
        };
        if (!s.Manual) items.Add(ImportanceMenu(s, true));
        if (merge != null) items.Add(Item("unmerge"));
        items.Add(Sub(Loc.L("Verschieben", "Move"), Theme.IMove, Item("moveUp"), Item("moveDown")));
        items.Add(Sep());
        items.Add(copy); items.Add(image); items.Add(InsertSubMenu(Loc.L("Schritt danach einfügen", "Insert step after"), true));
        items.Add(Sep());
        if (!s.Manual && s.Kind != "gap")
        {
            items.Add(Sub(Loc.L("Schritt teilen", "Split step"), null, Item("splitStep"), Item("resultStep")));
            items.Add(ReRecordSubMenu(ro));
            items.Add(Item("redactStep"));
        }
        if (s.Manual) items.Add(Item("deleteInserted"));
        return items;
    }

    List<object> ManyStepsMenu(List<ViewStep> multi)
    {
        var items = new List<object>
        {
            Item("merge"), Item("hide", multi[0].Hidden ? Loc.F("{0} Schritte einblenden", "Show {0} steps", multi.Count) : Loc.F("{0} Schritte ausblenden", "Hide {0} steps", multi.Count)),
            U.Mi(Loc.F("Hinweis zu {0} Schritten hinzufügen …", "Add note to {0} steps …", multi.Count), null, () => AddNoteToMany(multi), Theme.IComment), Sep(),
            Item("chapter", Loc.L("Kapitel vor dem ersten beginnen", "Start chapter before the first")), ImportanceMenu(multi[0], true), ImagesSubMenu(multi),
            Sub(Loc.L("Verschieben", "Move"), Theme.IMove, Item("moveUp"), Item("moveDown")), Item("rerecord"), Sep(),
        };
        if (multi.Any(x => x.Manual)) items.Add(Item("deleteInserted"));
        if (_view.Session.ReadOnly) foreach (var it in items.OfType<MenuItem>()) it.IsEnabled = false;
        return items;
    }

    /// <summary>Bilder mehrerer Schritte: zeigen, weglassen, Größe.</summary>
    MenuItem ImagesSubMenu(List<ViewStep> steps)
    {
        var sub = Sub(Loc.L("Bilder in der Anleitung", "Images in the guide"), Theme.ICamera,
            U.Mi(Loc.L("Bilder zeigen", "Show images"), null, () => BulkEdit(steps, se => se.Remove("showImage"))), U.Mi(Loc.L("Bilder weglassen", "Omit images"), null, () => BulkEdit(steps, se => se["showImage"] = false)), Sep(),
            U.Mi(Loc.L("Größe wie im Dokument", "Size as in document"), null, () => BulkEdit(steps, se => se.Remove("imageSize"))));
        foreach (var (id, name) in DocSettings.Sizes) { string k = id; sub.Items.Add(U.Mi(Loc.F("Größe {0}", "Size {0}", name), null, () => BulkEdit(steps, se => se["imageSize"] = k))); }
        return sub;
    }

    /// <summary>Befehlsknopf der Kopfzeile (Name, Symbol und Tooltip aus der Befehlstabelle).</summary>
    Button CmdButton(string id, string? text, int labelLevel = 0, string style = "Ghost")
    {
        var b = U.Btn(Glyphs.GetValueOrDefault(id), text, () => Run(id), TipOf(id), style);
        b.Margin = new Thickness(2, 0, 2, 0);
        if (labelLevel > 0 && b.Content is StackPanel sp && sp.Children.Count > 1 && sp.Children[1] is TextBlock t) _labels.Add((t, labelLevel));
        return b;
    }

    /// <summary>Knopf mit Menü (Pfeil rechts).</summary>
    Button MenuCmdButton(string glyph, string text, string tip, int labelLevel, Func<List<object>> items, string style = "Ghost")
    {
        var content = U.MenuContent(glyph, text);
        var b = U.Make(style).Named(string.IsNullOrEmpty(text) ? tip : text, tip); b.Content = content; b.ToolTip = tip; b.Margin = new Thickness(2, 0, 2, 0);
        b.Click += (_, _) => { InlineCommit(); OpenMenu(b, items()); };
        if (labelLevel > 0 && content.Children.Count > 1 && content.Children[1] is TextBlock t) _labels.Add((t, labelLevel));
        return b;
    }

    /// <summary>Nur für Entwickler-Schnappschüsse: jedes Menü der Menüleiste und das Rechtsklick-Menü öffnen und abbilden.</summary>
    internal void DevMenus()
    {
        void Flush() { var until = DateTime.Now.AddMilliseconds(450); while (DateTime.Now < until) Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle, () => { }); }
        if (_menuBar == null) return;
        if (_list.Items.Count > 1) _list.SelectedIndex = 1;
        Flush();
        foreach (var top in _menuBar.Items.OfType<MenuItem>())
        {
            top.IsSubmenuOpen = true; Flush();
            DevSnapshots.SaveOpenPopups(((string)top.Header).Replace("_", ""));
            top.IsSubmenuOpen = false; Flush();
        }
        // dazu die Menüs der Knöpfe: Schritt, Bild, Kopieren, Prüfen, Exportieren, Filter, weitere Werkzeuge
        void Shot(string name, FrameworkElement owner, IEnumerable<object> items)
        {
            OpenMenu(owner, items); Flush();
            DevSnapshots.SaveOpenPopups(name);
            foreach (var cm in OpenContextMenus()) cm.IsOpen = false;
            Flush();
        }
        if (Sel is { } s) Shot("Context", _undoBtn, OneStepMenu(s));
        Shot("Stage", _viewBorder, StageMenu());
        Shot("Copy", _undoBtn, CopyMenu());
        Shot("Review", _undoBtn, ReviewMenu());
        Shot("Export", _undoBtn, ExportMenu());
        Shot("Filter", _filterBtn, FilterItems());
        Shot("Tools", _paletteEl, MoreToolItems());
    }

    static IEnumerable<ContextMenu> OpenContextMenus() => PresentationSource.CurrentSources.OfType<System.Windows.Interop.HwndSource>()
        .Select(s => s.RootVisual).OfType<FrameworkElement>().Select(r => System.Windows.Media.VisualTreeHelper.GetChildrenCount(r) > 0 ? System.Windows.Media.VisualTreeHelper.GetChild(r, 0) : null)
        .OfType<FrameworkElement>().Select(FindMenu).OfType<ContextMenu>().ToList();

    static ContextMenu? FindMenu(DependencyObject d)
    {
        if (d is ContextMenu cm) return cm;
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(d); i++) if (FindMenu(System.Windows.Media.VisualTreeHelper.GetChild(d, i)) is { } r) return r;
        return null;
    }

    /// <summary>„Exportieren …“: Exportdialog mit dem zuletzt gewählten Format (wie Strg+E).</summary>
    void ShowExport() => Run("export");

    /// <summary>Hinweis zum gewählten Schritt (K oder Einfg): leerer Kasten in den Details; bei mehreren Schritten ein Dialog für alle.</summary>
    void AddNote()
    {
        var s = Sel; if (s == null) return;
        if (_list.SelectedItems.Count > 1) { AddNoteToMany(SelSteps); return; }
        AddNoteBox(s.Anchor, "note");
    }

    void AddNoteToMany(List<ViewStep> steps)
    {
        if (steps.Count == 0) return;
        var d = new InputDialog(Loc.F("Hinweis zu {0} Schritten hinzufügen", "Add note to {0} steps", steps.Count), "", null, kinds: true) { Owner = this };
        if (d.ShowDialog() != true || d.Value.Trim().Length == 0) return;
        Change(e => SessionEdits.Append(e, "comments", "uc", steps.Select(s =>
        {
            var nc = new System.Text.Json.Nodes.JsonObject { ["id"] = "", ["anchor"] = s.Anchor, ["text"] = d.Value.Trim(), ["createdUtc"] = Json.UtcNow(), ["by"] = "user", ["origin"] = "viewer" };
            SetNoteKind(nc, d.Kind);
            return nc;
        })));
    }
}
