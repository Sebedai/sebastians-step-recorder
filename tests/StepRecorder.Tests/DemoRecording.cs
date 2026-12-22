using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text.Json.Nodes;
using StepRecorder.Data;

namespace StepRecorder.Tests;

/// <summary>
/// Vorführaufnahme in echter Bildschirmgröße (1600 × 900) für Oberflächen-Schnappschüsse: ein Urlaubsantrag in einem erfundenen
/// Personalportal. Alle Namen und Daten sind ausgedacht. Die Regressionstests benutzen weiter <see cref="SyntheticSession"/>.
/// </summary>
static class DemoRecording
{
    const int W = 1600, H = 900;

    /// <summary>Zustand des gezeichneten Programms.</summary>
    sealed record Screen(string Page = "home", bool Drop = false, string Kind = "", string From = "", string To = "", string Deputy = "", bool Sent = false);

    // Lage der bedienten Elemente (Zeichnung und Ereignisse benutzen dieselben Rechtecke)
    static readonly Rectangle Nav = new(120, 262, 220, 40), New = new(1230, 168, 170, 42), Combo = new(400, 268, 420, 40), Item = new(400, 348, 420, 38),
        From_ = new(400, 356, 200, 40), To_ = new(620, 356, 200, 40), Deputy_ = new(400, 444, 420, 40), Send = new(400, 520, 170, 42), Ok = new(862, 508, 108, 38);

    static Bitmap Draw(Screen s)
    {
        var bmp = new Bitmap(W, H, PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        using (var bg = new LinearGradientBrush(new Rectangle(0, 0, W, H), Color.FromArgb(28, 60, 112), Color.FromArgb(94, 148, 196), 35f)) g.FillRectangle(bg, 0, 0, W, H);
        using var ui = new Font("Segoe UI", 15, GraphicsUnit.Pixel); using var bold = new Font("Segoe UI", 15, FontStyle.Bold, GraphicsUnit.Pixel);
        using var h1 = new Font("Segoe UI", 28, FontStyle.Bold, GraphicsUnit.Pixel); using var small = new Font("Segoe UI", 13, GraphicsUnit.Pixel);
        Color ink = Color.FromArgb(32, 36, 44), grey = Color.FromArgb(110, 118, 130), accent = Color.FromArgb(0, 103, 120), line = Color.FromArgb(216, 220, 226);
        void Box(Rectangle r, Color fill, Color? border = null, int radius = 6)
        {
            using var p = new GraphicsPath(); int d = radius * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure();
            using var b = new SolidBrush(fill); g.FillPath(b, p);
            if (border is { } c) { using var pen = new Pen(c); g.DrawPath(pen, p); }
        }
        void Text(string t, Font f, Color c, float x, float y) { using var b = new SolidBrush(c); g.DrawString(t, f, b, x, y); }
        void Center(string t, Font f, Color c, Rectangle r) { using var b = new SolidBrush(c); using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }; g.DrawString(t, f, b, r, sf); }
        // Fenster mit Titelleiste und Navigation
        Box(new Rectangle(100, 50, 1400, 770), Color.White, Color.FromArgb(150, 160, 175), 10);
        Box(new Rectangle(100, 50, 1400, 44), Color.FromArgb(243, 245, 248), null, 10);
        Text("Personalportal", ui, ink, 122, 61); Center("✕", ui, grey, new Rectangle(1446, 50, 50, 44)); Center("☐", ui, grey, new Rectangle(1398, 50, 50, 44)); Center("—", ui, grey, new Rectangle(1350, 50, 50, 44));
        using (var b = new SolidBrush(Color.FromArgb(248, 249, 251))) g.FillRectangle(b, 101, 94, 260, 716);
        Text("Muster GmbH", bold, accent, 128, 122);
        string[] nav = { "Übersicht", "Abwesenheiten", "Zeiterfassung", "Dokumente", "Kontakte" };
        for (int i = 0; i < nav.Length; i++)
        {
            var r = new Rectangle(120, 210 + i * 52, 220, 40);
            bool on = i == (s.Page == "home" ? 0 : 1);
            if (on) Box(r, Color.FromArgb(222, 240, 243));
            Text(nav[i], on ? bold : ui, on ? accent : ink, r.X + 18, r.Y + 10);
        }
        void Field(string label, Rectangle r, string value, bool combo = false)
        {
            Text(label, small, grey, r.X, r.Y - 22);
            Box(r, Color.White, line, 4); Text(value, ui, ink, r.X + 12, r.Y + 10);
            if (combo) Center("⌄", ui, grey, new Rectangle(r.Right - 36, r.Y - 4, 30, r.Height));
        }
        if (s.Page == "home")
        {
            Text("Guten Tag, Alex Beispiel", h1, ink, 396, 122);
            for (int i = 0; i < 3; i++)
            {
                var r = new Rectangle(400 + i * 350, 200, 326, 170); Box(r, Color.White, line, 8);
                Text(new[] { "Resturlaub", "Offene Aufgaben", "Nächster Feiertag" }[i], small, grey, r.X + 22, r.Y + 22);
                Text(new[] { "18 Tage", "2", "3. Oktober" }[i], h1, ink, r.X + 18, r.Y + 52);
            }
            Text("Neuigkeiten", bold, ink, 400, 410);
            for (int i = 0; i < 4; i++) { using var pen = new Pen(line); g.DrawLine(pen, 400, 450 + i * 56, 1450, 450 + i * 56); Text(new[] { "Neue Reisekostenrichtlinie", "Sommerfest am 20. Juni", "Wartung des Portals am Samstag", "Kantine: Speiseplan für diese Woche" }[i], ui, ink, 404, 466 + i * 56); }
        }
        else
        {
            Text(s.Page == "list" ? "Abwesenheiten" : "Neuer Antrag", h1, ink, 396, 122);
            if (s.Page == "list")
            {
                Box(New, accent, null, 5); Center("Neuer Antrag", bold, Color.White, New);
                string[] rows = { "Erholungsurlaub   ·   06.04.2026 – 10.04.2026   ·   genehmigt", "Fortbildung   ·   18.02.2026   ·   genehmigt", "Erholungsurlaub   ·   27.12.2025 – 31.12.2025   ·   genehmigt" };
                for (int i = 0; i < rows.Length; i++) { var r = new Rectangle(400, 240 + i * 66, 1050, 54); Box(r, Color.White, line, 6); Text(rows[i], ui, ink, r.X + 20, r.Y + 17); }
            }
            else
            {
                Field("Art der Abwesenheit", Combo, s.Kind.Length > 0 ? s.Kind : "Bitte wählen", true);
                Field("Von", From_, s.From); Field("Bis", To_, s.To); Field("Vertretung", Deputy_, s.Deputy);
                Box(Send, accent, null, 5); Center("Antrag senden", bold, Color.White, Send);
                Box(new Rectangle(880, 246, 520, 150), Color.FromArgb(246, 248, 250), null, 8);
                Text("Resturlaub 2026", bold, ink, 906, 268); Text("Verfügbar: 18 Tage", ui, grey, 906, 302); Text("Beantragt: " + (s.To.Length > 0 ? "10 Tage" : "–"), ui, grey, 906, 330);
                if (s.Drop)
                {
                    Box(new Rectangle(Combo.X, 312, Combo.Width, 160), Color.White, Color.FromArgb(170, 178, 190), 6);
                    Box(new Rectangle(Item.X + 4, Item.Y, Item.Width - 8, Item.Height), Color.FromArgb(222, 240, 243), null, 4);
                    Text("Bitte wählen", ui, grey, 414, 322); Text("Erholungsurlaub", ui, ink, 414, Item.Y + 9); Text("Fortbildung", ui, ink, 414, 396); Text("Sonderurlaub", ui, ink, 414, 432);
                }
            }
            if (s.Sent)
            {
                using (var b = new SolidBrush(Color.FromArgb(70, 0, 0, 0))) g.FillRectangle(b, 101, 94, 1398, 725);
                Box(new Rectangle(600, 350, 400, 220), Color.White, Color.FromArgb(150, 160, 175), 8);
                Text("Antrag gesendet", h1, ink, 622, 374); Text("Ihr Antrag liegt jetzt zur Genehmigung vor.", ui, grey, 626, 426); Text("Vorgang 4711", ui, grey, 626, 452);
                Box(Ok, accent, null, 5); Center("OK", bold, Color.White, Ok);
            }
        }
        using (var b = new SolidBrush(Color.FromArgb(235, 238, 243, 248))) g.FillRectangle(b, 0, H - 48, W, 48);
        Center("Suche", small, grey, new Rectangle(700, H - 48, 200, 48)); Text("14:30", small, ink, W - 70, H - 32);
        return bmp;
    }

    /// <param name="pauseSeconds">Größer 0: nach dem zweiten Klick war die Aufnahme so lange angehalten.</param>
    public static string Create(string folder, int pauseSeconds = 0)
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        const string Start = "2026-06-15T12:30:05.000000Z", End = "2026-06-15T12:31:18.000000Z";
        JsonObject Screen0() => new() { ["x"] = 0, ["y"] = 0, ["w"] = W, ["h"] = H };
        var manifest = new JsonObject
        {
            ["format"] = "steprec", ["schemaVersion"] = "1.0", ["sessionId"] = Json.NewUuid7(), ["title"] = "Urlaubsantrag stellen",
            ["state"] = "recording", ["createdUtc"] = Start, ["timeZone"] = new JsonObject { ["id"] = "W. Europe Standard Time", ["offsetMin"] = 120 },
            ["parts"] = new JsonArray(new JsonObject { ["part"] = 0, ["startUtc"] = Start, ["tStart"] = 0, ["qpcFrequency"] = 10000000, ["qpcAtStart"] = 1, ["tickCountAtStart"] = 1 }),
            ["recorder"] = new JsonObject { ["name"] = AppInfo.Name, ["version"] = "demo", ["arch"] = "x64", ["elevated"] = false, ["captureHost"] = "process" },
            ["environment"] = new JsonObject { ["inputSettings"] = new JsonObject { ["doubleClickTimeMs"] = 500, ["doubleClickWidth"] = 4, ["doubleClickHeight"] = 4, ["dragWidth"] = 4, ["dragHeight"] = 4, ["wheelScrollLines"] = 3, ["hoverTimeMs"] = 400 } },
            ["topology"] = new JsonObject(), ["settings"] = new JsonObject { ["language"] = "de" }, ["history"] = new JsonArray()
        };
        using var w = SessionWriter.Create(folder, manifest);
        long inSeq = 0, t = 0; int frame = 0;
        long E(JsonObject o) => w.Append(o);
        E(new JsonObject { ["t"] = 0, ["type"] = "session.start", ["part"] = 0, ["schemaVersion"] = "1.0", ["sessionId"] = manifest["sessionId"]!.GetValue<string>(), ["utc"] = Start });
        E(new JsonObject { ["t"] = 0, ["type"] = "system", ["kind"] = "environment" });
        E(new JsonObject { ["t"] = 0, ["type"] = "display.topology", ["epoch"] = 0, ["reason"] = "initial", ["virtual"] = Screen0(), ["monitors"] = new JsonArray(new JsonObject { ["id"] = "M1", ["name"] = "\\\\.\\DISPLAY1", ["primary"] = true, ["vx"] = 0, ["vy"] = 0, ["w"] = W, ["h"] = H, ["dpi"] = 96, ["scale"] = 1.0, ["rotation"] = 0, ["backend"] = "gdi" }) });
        E(new JsonObject { ["t"] = 0, ["type"] = "keystate.sync", ["reason"] = "initial", ["down"] = new JsonArray(), ["mouseDown"] = new JsonArray(), ["locks"] = new JsonArray() });
        E(new JsonObject { ["t"] = 0, ["type"] = "scope.change", ["mode"] = "screen", ["monitors"] = "all", ["reason"] = "initial" });
        JsonObject Rect(Rectangle r) => new() { ["m"] = "M1", ["x"] = r.X, ["y"] = r.Y, ["w"] = r.Width, ["h"] = r.Height };
        E(new JsonObject { ["t"] = 0, ["type"] = "window.info", ["win"] = "w1", ["hwnd"] = "0x00001000", ["pid"] = 10, ["process"] = "personalportal.exe", ["title"] = "Personalportal", ["kind"] = "window", ["ep"] = 0, ["rect"] = Rect(new Rectangle(100, 50, 1400, 770)) });
        E(new JsonObject { ["t"] = 0, ["type"] = "window.foreground", ["win"] = "w1" });

        void Frame(long at, Screen s, string trigger, long? refSeq)
        {
            using var bmp = Draw(s); using var ms = new MemoryStream(); bmp.Save(ms, ImageFormat.Png);
            var f = new JsonObject { ["t"] = at, ["type"] = "frame", ["id"] = $"f{++frame:000000}", ["ep"] = 0, ["m"] = "M1", ["w"] = W, ["h"] = H, ["trigger"] = trigger, ["store"] = new JsonObject { ["kind"] = "key", ["blob"] = w.WriteBlob(ms.ToArray()), ["bytes"] = ms.Length } };
            if (refSeq != null) f["ref"] = refSeq;
            if (trigger == "preInput") f["guarantee"] = "beforeInput";
            if (trigger == "settle") f["settle"] = new JsonObject { ["reason"] = "quiet", ["quietMs"] = 300 };
            E(f);
        }
        int rid = 100;
        void Click(Screen before, Screen after, Rectangle r, string type, string name, int waitMs)
        {
            t += 2_400_000; int x = r.X + r.Width / 2, y = r.Y + r.Height / 2;
            inSeq++;
            long down = E(new JsonObject { ["t"] = t, ["inSeq"] = inSeq, ["type"] = "mouse.down", ["ep"] = 0, ["m"] = "M1", ["x"] = x, ["y"] = y, ["button"] = "primary", ["physButton"] = "left", ["win"] = "w1", ["fg"] = "w1" });
            Frame(t - 50_000, before, "preInput", down);
            E(new JsonObject { ["t"] = t + 10_000, ["tObs"] = t + 40_000, ["type"] = "element", ["trigger"] = "buttonDown", ["ref"] = down, ["status"] = "ok", ["src"] = "uia", ["ms"] = 30, ["ep"] = 0, ["m"] = "M1", ["x"] = x, ["y"] = y, ["win"] = "w1", ["el"] = new JsonObject { ["rid"] = "42." + ++rid, ["ct"] = type, ["name"] = name, ["rect"] = Rect(r) } });
            long up = E(new JsonObject { ["t"] = t + 80_000, ["inSeq"] = ++inSeq, ["type"] = "mouse.up", ["ep"] = 0, ["m"] = "M1", ["x"] = x, ["y"] = y, ["button"] = "primary", ["physButton"] = "left", ["win"] = "w1", ["fg"] = "w1" });
            t += 80_000 + waitMs * 1000L;
            Frame(t, after, "settle", up);
        }
        void Type(Screen before, Screen after, Rectangle r, string name, string text)
        {
            t += 1_200_000; string id = "42." + ++rid;
            JsonObject El(string? value = null) => new JsonObject { ["rid"] = id, ["ct"] = "Edit", ["name"] = name, ["rect"] = Rect(r), ["value"] = value }.Clean();
            long focus = E(new JsonObject { ["t"] = t, ["type"] = "focus", ["win"] = "w1", ["ctx"] = "textField", ["ctxSrc"] = "uia", ["el"] = El() });
            E(new JsonObject { ["t"] = t, ["type"] = "element", ["trigger"] = "focus", ["ref"] = focus, ["status"] = "ok", ["src"] = "uia", ["ms"] = 10, ["win"] = "w1", ["ep"] = 0, ["m"] = "M1", ["el"] = El("") });
            E(new JsonObject { ["t"] = t + 100, ["type"] = "ui.value", ["el"] = El(), ["win"] = "w1", ["phase"] = "focusIn", ["value"] = "" });
            t += 700_000; bool first = true; long last = 0;
            foreach (char c in text)
            {
                uint vk = char.IsLetterOrDigit(c) ? char.ToUpperInvariant(c) : c == '.' ? 0xBEu : 0x20u;
                string key = char.IsLetterOrDigit(c) ? char.ToUpperInvariant(c).ToString() : c == '.' ? "OemPeriod" : "Space";
                long s = E(new JsonObject { ["t"] = t, ["inSeq"] = ++inSeq, ["type"] = "key.down", ["vk"] = vk, ["sc"] = 1, ["key"] = key, ["hkl"] = "04070407", ["ch"] = c.ToString(), ["locks"] = new JsonArray(), ["fg"] = "w1", ["focus"] = focus, ["ctx"] = "textField" });
                if (first) { first = false; Frame(t - 50_000, before, "preInput", s); }
                last = E(new JsonObject { ["t"] = t + 40_000, ["inSeq"] = ++inSeq, ["type"] = "key.up", ["vk"] = vk, ["sc"] = 1, ["key"] = key, ["fg"] = "w1" });
                t += 110_000;
            }
            E(new JsonObject { ["t"] = t + 300_000, ["type"] = "ui.value", ["el"] = El(), ["win"] = "w1", ["phase"] = "poll", ["value"] = text });
            t += 400_000;
            Frame(t, after, "settle", last);
        }
        Screen home = new(), list = new("list"), form = new("form"), drop = form with { Drop = true }, kind = form with { Kind = "Erholungsurlaub" }, start = kind with { From = "13.07.2026" }, to = start with { To = "24.07.2026" }, full = to with { Deputy = "Kim Beispiel" };
        Frame(0, home, "sessionStart", null);
        Click(home, list, Nav, "ListItem", "Abwesenheiten", 640);
        Click(list, form, New, "Button", "Neuer Antrag", 420);
        if (pauseSeconds > 0)
        {
            t += 900_000; long from = t;
            JsonObject Gap(string phase) => new() { ["t"] = t, ["type"] = "gap", ["gapId"] = "g1", ["phase"] = phase, ["cause"] = "paused", ["tFrom"] = from, ["channels"] = new JsonArray("all"), ["inputLost"] = "possible" };
            E(Gap("begin")); E(new JsonObject { ["t"] = t, ["type"] = "session.pause", ["reason"] = "user", ["gapId"] = "g1" });
            t += pauseSeconds * 1_000_000L;
            var over = Gap("end"); over["tTo"] = t; E(over); E(new JsonObject { ["t"] = t, ["type"] = "session.resume", ["gapId"] = "g1" });
        }
        Click(form, drop, Combo, "ComboBox", "Art der Abwesenheit", 300);
        Click(drop, kind, Item, "ListItem", "Erholungsurlaub", 300);
        Type(kind, start, From_, "Von", "13.07.2026");
        Type(start, to, To_, "Bis", "24.07.2026");
        Type(to, full, Deputy_, "Vertretung", "Kim Beispiel");
        Click(full, full with { Sent = true }, Send, "Button", "Antrag senden", 2600);
        t += 900_000;
        E(new JsonObject { ["t"] = t, ["tObs"] = t + 10_000, ["type"] = "comment", ["id"] = "c1", ["text"] = "Die Vorgangsnummer notieren" });
        Click(full with { Sent = true }, list, Ok, "Button", "OK", 500);
        // Befehl in einem Terminal: dort ist kein Passwortfeld erkennbar – die Eingabe muss durchgesehen werden
        t += 1_500_000;
        E(new JsonObject { ["t"] = t, ["type"] = "window.info", ["win"] = "w3", ["hwnd"] = "0x00003000", ["pid"] = 30, ["process"] = "WindowsTerminal.exe", ["class"] = "CASCADIA_HOSTING_WINDOW_CLASS", ["title"] = "PowerShell", ["kind"] = "window", ["surface"] = "partial", ["surfaceKind"] = "terminal" });
        E(new JsonObject { ["t"] = t, ["type"] = "window.foreground", ["win"] = "w3" });
        long tf = E(new JsonObject { ["t"] = t + 10_000, ["type"] = "focus", ["win"] = "w3", ["ctx"] = "nonText", ["ctxSrc"] = "uia", ["el"] = new JsonObject { ["rid"] = "77.1", ["ct"] = "Text", ["name"] = "PowerShell" } });
        t += 100_000;
        foreach (char c in "exit")
        {
            uint vk = char.ToUpperInvariant(c);
            E(new JsonObject { ["t"] = t, ["inSeq"] = ++inSeq, ["type"] = "key.down", ["vk"] = vk, ["sc"] = 1, ["key"] = char.ToUpperInvariant(c).ToString(), ["hkl"] = "04070407", ["ch"] = c.ToString(), ["locks"] = new JsonArray(), ["fg"] = "w3", ["focus"] = tf, ["ctx"] = "nonText" });
            E(new JsonObject { ["t"] = t + 30_000, ["inSeq"] = ++inSeq, ["type"] = "key.up", ["vk"] = vk, ["sc"] = 1, ["key"] = char.ToUpperInvariant(c).ToString(), ["fg"] = "w3" });
            t += 80_000;
        }
        E(new JsonObject { ["t"] = t, ["inSeq"] = ++inSeq, ["type"] = "key.down", ["vk"] = 13, ["sc"] = 28, ["key"] = "Enter", ["hkl"] = "04070407", ["locks"] = new JsonArray(), ["fg"] = "w3", ["focus"] = tf, ["ctx"] = "nonText" });
        E(new JsonObject { ["t"] = t + 30_000, ["inSeq"] = ++inSeq, ["type"] = "key.up", ["vk"] = 13, ["sc"] = 28, ["key"] = "Enter", ["fg"] = "w3" });
        long end = t + 3_000_000;
        E(new JsonObject { ["t"] = end, ["type"] = "session.stop", ["reason"] = "user", ["utc"] = End });
        w.Close(end, m => { m["state"] = "complete"; m["durationUs"] = end; m["endedUtc"] = End; });
        return folder;
    }
}
