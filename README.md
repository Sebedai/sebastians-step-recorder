English version: [README.en.md](README.en.md)

# Sebastians Step Recorder

**Arbeitsschritte einmal vorführen – daraus entsteht eine fertige Anleitung mit Bildern.**

Sebastians Step Recorder zeichnet auf, was Sie am Windows-PC tun: jeden Klick, jede Eingabe, jede Tastenkombination – samt Bildschirmfoto und dem Namen des angeklickten Bedienelements. Daraus entstehen Bedienungsanleitungen als PDF, Word, HTML, PowerPoint, Markdown oder animiertes GIF, ein Paket für KI-Assistenten oder ein AutoHotkey-Skript, das den Ablauf wiederholt.

Eine einzelne Datei, keine Installation, keine Adminrechte, kein Internet. Das Programm ist in seinen eigenen Bildschirmfotos nie zu sehen. **Kostenlos, auch beruflich** – der Quellcode ist öffentlich ([Lizenz: MITNC-1.0](#lizenz)).

**[⬇ Download: SebastiansStepRecorder.exe](https://github.com/Sebedai/sebastians-step-recorder/releases/latest)**

---

## Inhalt

- [Schnellstart](#schnellstart)
- [Der Zweck der Aufnahme](#der-zweck-der-aufnahme)
- [Während der Aufnahme](#während-der-aufnahme)
- [Der Editor](#der-editor)
- [Bedienungsanleitungen gestalten](#bedienungsanleitungen-gestalten)
- [Exportformate](#exportformate)
- [Datenschutz](#datenschutz)
- [Für KI und Automatisierung](#für-ki-und-automatisierung)
- [Für Software-Entwickler](#für-software-entwickler)
- [Systemvoraussetzungen und Hinweise](#systemvoraussetzungen-und-hinweise)
- [Häufige Fragen](#häufige-fragen)
- [Lizenz](#lizenz)

---

## Schnellstart

1. **`SebastiansStepRecorder.exe` herunterladen** und an einen beliebigen Ort legen, z. B. `C:\Tools\` oder einen USB-Stick. Doppelklick startet das Programm.
2. **„Ganzer Bildschirm“ anklicken** (oder einfach die Eingabetaste drücken) – die Aufnahme startet sofort. Für ein einzelnes Programm oder einen Teil des Bildschirms gibt es „Ein Programm“ und „Ausschnitt“.
3. **Vorführen:** ganz normal arbeiten; jeder Klick wird ein Schritt mit Bild. Zum Beenden **Strg+Umschalt+F10** drücken oder in der Aufnahmeleiste auf „Stopp“ klicken.
4. **Weitergeben:** Der Editor öffnet sich mit allen Schritten, Bildern und fertigen Texten. Kurz darüberlesen, dann **Exportieren** und PDF, Word, HTML oder PowerPoint wählen – oder **Kopieren** und die Anleitung in eine E-Mail, nach Word oder Teams einfügen.

Mehr braucht es nicht. Titelseite, Kapitel, Schwärzen, Übersetzen und alles andere weiter unten stehen bereit, wenn Sie sie brauchen.

**Nur schnell ein Bild?** „Nur ein Bildschirmfoto“ auf der Startseite nimmt einen Bereich auf, den Sie gleich beschriften, schwärzen und kopieren können.

Beim ersten Start warnt Windows SmartScreen eventuell, weil die Datei nicht signiert ist: „Weitere Informationen“ → „Trotzdem ausführen“.

---

## Der Zweck der Aufnahme

Über den drei Startknöpfen steht, wofür die Aufnahme gedacht ist. Im Zweifel passt **„Anleitung“**. Der Zweck legt fest, wie genau aufgezeichnet wird und was nach dem Stopp geschieht. Mehr Detail heißt genauere KI- und Skript-Ausgaben, aber auch größere Aufnahmen.

| Zweck | Gedacht für | Detailgrad | Nach dem Stopp |
|---|---|---|---|
| **Anleitung** | Schritt-für-Schritt-Anleitungen für Menschen | **Schlank:** Klicks, Eingaben und Tasten; keine Mauswege; Zusatzbilder nur bei großen Änderungen | Editor öffnet sich |
| **Support-Fall** | Fehler für den Helpdesk nachvollziehbar machen | **Ausführlich:** alle Eingaben inklusive Mauswegen; Zusatzbilder auch bei kleinen Änderungen; erweiterter Programmkontext | Eingaben prüfen, dann entsteht ein ZIP-Paket |
| **KI-Spur** | Abläufe für KI-Assistenten oder AutoHotkey | **Vollständig:** alles; Zusatzbilder bei jeder sichtbaren Änderung; erweiterter Programmkontext | KI-Export öffnet sich |
| **Fehler nachstellen** | Einen Fehler für Entwickler belegen | **Ausführlich** wie Support-Fall, Ziel und erwartetes Ergebnis gleich mit erfasst, Programm-Kontext (Programmende, Hänger, Build-Stand) | Editor springt zur Fehlerstelle |
| **Eigene** | Wenn Sie es genau selbst bestimmen wollen | **Frei wählbar:** Eingabearten, Zusatzbilder, Programmkontext, Aktion nach dem Stopp | wählbar |

„Anpassen …“ übernimmt den Detailgrad eines Zwecks als Ausgangspunkt für „Eigene“. Unter **„Mehr Optionen“** stehen Countdown, Bildschirm, Titel und die Angaben „Worum geht es?“, „Erwartetes Ergebnis“ und „Bezug“ (z. B. eine Ticketnummer). Ziel und erwartetes Ergebnis stehen später in der Einleitung der Anleitung, alle drei Angaben im Fehlerbericht und im KI-Paket.

### Wann entstehen Bilder?

**Immer** entstehen zu jeder Eingabe zwei Bilder: eines direkt **vor** der Eingabe und eines, sobald der Bildschirm **danach** 0,3 Sekunden ruhig ist (spätestens nach 3 Sekunden).

**Zusatzbilder** entstehen, wenn sich der Bildschirm ändert, ohne dass Sie etwas eingeben – z. B. weil ein Programm lädt. Sie werden aufgenommen, sobald der Bildschirm danach 0,3 Sekunden ruhig ist, bei Dauerbewegung spätestens nach 5 Sekunden. Wie groß die Änderung dafür sein muss, legt die Einstellung fest:

| Einstellung | Zusatzbild ab einer Änderung von … | Beispiele | Höchstens alle | Zweck |
|---|---|---|---|---|
| **Nur große Änderungen** | ca. 2 % des Bildschirms (etwa 200 × 200 Pixel bei Full HD) | neues Fenster, Seitenwechsel | 2 Sekunden | Anleitung |
| **Auch kleine Änderungen** | ca. 0,1 % (etwa 45 × 45 Pixel) | Meldung, Tooltip, Statusanzeige | 0,5 Sekunden | Support-Fall |
| **Jede sichtbare Änderung** | ca. 0,01 % (etwa 15 × 15 Pixel) | Fortschrittsbalken, Zähler, Ladeanimation | 0,25 Sekunden | KI-Spur |

**Erweiterter Programmkontext** bedeutet: Zusätzlich werden Menüpfade, Listeneinträge, Explorer-Ordner, Browser-Adressen, Office-Dokumente und Statusleisten gelesen. Für Anleitungen reicht der Basis-Kontext, für gute AutoHotkey-Skripte und KI-Auswertungen lohnt sich der erweiterte.

---

## Während der Aufnahme

Oben auf dem Bildschirm schwebt eine schmale **Aufnahmeleiste** mit Zeit, Schrittzahl und den Knöpfen für Pause, Stopp, Kommentar, Marker und Privattaste. Alles Seltenere steht im Menü „⋯“: letzten Schritt zurücknehmen, letzte Eingabe schwärzen, Schnappschuss, Diktat, Aufnahme verwerfen.

Der **Rahmen** um den aufgenommenen Bereich zeigt, was gerade gilt: rot – es wird aufgenommen, grau gestrichelt – Pause, rot gestrichelt mit Schloss – privat. Leiste und Rahmen sind auf den Bildern nie zu sehen.

Die Leiste lässt sich in den **Infobereich der Taskleiste** (unten rechts) minimieren: Ein Klick auf das Symbol blendet sie ein oder aus, ein Rechtsklick öffnet ein Menü mit allen Befehlen. Unter Windows 11 liegt das Symbol zunächst im Überlauf „^“; über *Taskleisteneinstellungen → Andere Taskleistensymbole* lässt es sich dauerhaft anzeigen.

| Tastenkürzel | Wirkung |
|---|---|
| **Strg+Umschalt+F9** | Aufnahme sofort starten · Pause / Fortsetzen |
| **Strg+Umschalt+F10** | Aufnahme beenden und speichern |
| **Strg+Umschalt+F8** | Privattaste: Eingaben werden nur gezählt, nicht gespeichert |
| **Strg+Umschalt+F6** | Letzten Schritt zurücknehmen |
| **Strg+Umschalt+F12** | Kommentar eingeben |
| **Strg+Umschalt+F5** | Diktat ein/aus: Gesprochenes wird zu Kommentaren |
| **Strg+Umschalt+F7** | Marker setzen |
| **Strg+Umschalt+F1** | Fehlerstelle markieren |
| **Strg+Umschalt+F2** | Marker „Erwartet“ |
| **Strg+Umschalt+F11** | Schnappschuss |
| **Strg+Umschalt+F4** | Leiste ein-/ausblenden (in den Infobereich minimieren) |
| **Strg+Umschalt+F3** | Bildschirmfoto: Bereich wählen, im Editor beschriften, kopieren (während einer Aufnahme: Schnappschuss) |

Alle Kürzel lassen sich unter *Einstellungen → Tastenkürzel* ändern.

**Diktat:** Statt zu tippen, sprechen Sie Ihre Erklärungen einfach. Jeder Satz wird als Kommentar an der Stelle gespeichert, an der Sie ihn begonnen haben. Die Erkennung läuft offline über die Windows-Spracherkennung; das Mikrofon ist nur offen, solange das Diktat läuft (rotes Mikrofon in der Leiste), und gespeichert wird nur der Text.

**Countdown und Signaltöne:** Auf Wunsch zählt das Programm vor dem Start herunter und gibt kurze Töne bei Start, Stopp, Pause und Markern aus (*Einstellungen → Aufnahme*) – praktisch, wenn keine Leiste zu sehen ist.

---

## Der Editor

Nach der Aufnahme öffnet sich der Editor: links die Schritte, in der Mitte das Bild, rechts der Text dazu. Oft genügt ein Blick auf die Texte und ein Klick auf **Exportieren**. Alles andere hält sich zurück, bis Sie es brauchen.

### So finden Sie alles

- **Drei Knöpfe** für das Wichtigste: **Prüfen**, **Kopieren** und **Exportieren**. Alles Übrige steht in vier Menüs: *Datei, Bearbeiten, Ansicht, Hilfe*.
- **Befehl suchen (Strg+Umschalt+P):** Ein Wort genügt, auch ein alltägliches wie „drucken“, „Passwort“ oder „unkenntlich“. Eine Zahl springt zu diesem Schritt.
- **Rechtsklick** auf einen Schritt oder das Bild zeigt, was dort möglich ist. **F1** zeigt alle Tastenkürzel.
- **Passende Vorschläge:** Unter der Kopfzeile erscheint höchstens ein Vorschlag, der gerade sinnvoll ist – etwa eine Eingabe ansehen, die vertraulich sein könnte, eine veraltete Exportdatei aktualisieren oder eine lange Anleitung in Kapitel gliedern. Abschaltbar unter *Einstellungen → Allgemein*.

### Schritte

- **Nummern wie in der fertigen Anleitung.** Pausen und Privatmodus erscheinen als Trennzeile, nicht als Schritt.
- **Umsortieren** durch Ziehen, **ausblenden** mit Entf, als Haupt- oder Nebenschritt einstufen – auch mehrere zugleich (Strg+Klick, Umschalt+Klick).
- **Automatisch aufgeräumt:** Beim ersten Öffnen blendet der Editor überflüssige Schritte aus – den Klick ins Feld direkt vor der Eingabe, doppelte Klicks, Fensterwechsel hin und sofort zurück, wieder gelöschte Eingaben. Nichts wird gelöscht: Strg+Z macht es rückgängig, *Prüfen → Aufräumen …* nennt zu jedem den Grund.
- **Eigene Schritte:** ein Text oder ein Bild – aus einer Datei, aus der Zwischenablage (Strg+V), in die Liste gezogen oder als neues Bildschirmfoto.
- **Bild ersetzen oder neu aufnehmen**, wenn sich die Oberfläche geändert hat; das Original lässt sich jederzeit wiederherstellen.
- **Abschnitt neu aufnehmen und ersetzen (Strg+R):** Schritte markieren und neu vorführen – die neuen treten an die Stelle der alten. Strg+Z nimmt die Ersetzung zurück.
- **Schritt teilen:** aus einem Schritt zwei machen, oder das Bild nach der Aktion als eigenen Ergebnisschritt zeigen.
- **Finden:** Schritte suchen (Strg+F), Suchen und Ersetzen in allen Texten (Strg+H), zu einem Schritt springen (Strg+G), Lesezeichen (Strg+Umschalt+L) und Filter für Lesezeichen, ungeprüfte Eingaben und langsame Schritte.

### Texte

- **Überschrift und Anleitungstext** entstehen automatisch und lassen sich direkt bearbeiten, mit Rechtschreibprüfung. Menüs erscheinen als Pfad („Datei › Speichern unter“), Schaltflächen im Menüband mit ihrer Gruppe.
- **Formatierung:** **fett** (Strg+B), *kursiv* (Strg+I), Eingaben wie `notiz.txt` (Strg+E), Tasten, Namen von Schaltflächen, Links (Strg+K), Aufzählungen und Nummerierungen. Sie erscheint in PDF, Word, HTML und Markdown.
- **Querverweise, Variablen und Tabellen** über „＋“ im Textfeld: „siehe Schritt 2.3“ stimmt auch nach dem Umsortieren, {{Produkt}} oder {{Version}} werden einmal auf der Titelseite festgelegt.
- **Textbausteine (Strg+Umschalt+B)** für oft gebrauchte Texte und **Begriffe ersetzen** für eigene Namen (z. B. „SAP Easy Access=SAP-Startseite“) – beides unter *Einstellungen → Anleitungen*.
- **Deutsch und Englisch:** Unter *Ansicht → Textsprache* pflegen Sie beide Fassungen – aus einer Aufnahme werden zwei Anleitungen. *Prüfen → Übersetzungen …* zeigt alle eigenen Texte nebeneinander und tauscht sie als CSV mit einem Übersetzungsbüro aus.

### Bilder

- **Ausschnitt nach Wahl:** ganzer Bildschirm, nur das Anwendungsfenster oder der Bereich um die Aktion mit kleiner Übersicht; Vorher- und Nachher-Bild (W).
- **Zeichenwerkzeuge:** Pfeil, Rahmen, Hervorheben, Text, Nummern, Schwärzen und Zuschneiden; unter „⋯“ außerdem Linie, Freihand, Ellipse, Sprechblase, Stempel, Lupe, Spotlight, Verpixeln und Weichzeichnen. Zwölf Farben, freie Farbwahl und Pipette.
- **Zeichnungen wiederverwenden:** mit Strg+C und Strg+V in andere Schritte übernehmen, mit Strg+D verdoppeln, mit den Pfeiltasten genau setzen. Nummern zählen nach dem Löschen automatisch neu.
- **Mausmarken:** Klickpunkt, Zugweg, angeklicktes Element, gedrückte Tasten und auf Wunsch die Schrittnummer – einzeln abschaltbar und in vier Stilen (*Ansicht → Mausmarken*).
- **Groß ansehen und mitnehmen:** Zoom (Strg+Mausrad), Großansicht (F11 oder Doppelklick), Bild kopieren (Strg+C); ein Rechtsklick auf das Bild speichert den Schritt als kurzen GIF-Clip.

### Prüfen

- **Durchsicht der Eingaben:** auffällige Eingaben ansehen und freigeben, bevor die Anleitung weitergegeben wird ([Datenschutz](#datenschutz)).
- **Qualitätsprüfung (F8):** fehlende Texte und Bilder, unklare Ziele, zu lange Sätze, mehrere Handlungen in einem Schritt, falsche Anrede, Füllwörter, Passiv und Lesbarkeit.
- **Reaktionszeiten:** Langsame Schritte zeigen in der Liste, wie lange die Anwendung gebraucht hat; der Filter „Nur langsame Schritte“ sammelt sie.
- **Vergleichen (F7):** zwei Aufnahmen desselben Ablaufs gegenüberstellen – beide Bilder nebeneinander mit hervorgehobenen Unterschieden, dazu die Zeiten; als Markdown speicherbar.

### Ansehen und weitergeben

- **Exportieren:** PDF, Word, HTML oder PowerPoint mit einem Klick. Weitere Formate und Optionen mit Strg+E, mehrere Formate und Sprachen auf einmal mit F12. Ändern Sie danach noch etwas, bietet der Editor an, dieselbe Datei zu aktualisieren.
- **Kopieren:** die ganze Anleitung für E-Mail, Word oder Teams, einen Schritt (Strg+M) oder alle (Strg+Umschalt+M) als Markdown, oder einen fertigen Fehlerbericht für ein Ticket.
- **Seitenansicht (Strg+F2):** die Seiten der fertigen Anleitung direkt im Editor, so wie das PDF sie enthält. Jede Änderung erscheint nach einem Augenblick.
- **Vorschau im Browser** (unter *Exportieren*) und **Drucken (Strg+P)**.
- **Präsentieren (Umschalt+F5):** die Anleitung im Vollbild – auch in einer Bildschirmfreigabe, solange keine Aufnahme läuft. **Abspielen (F5)** zeigt die Schritte als Diashow im Editor.

**Nichts geht verloren:** Alles wird automatisch gespeichert, Rückgängig (Strg+Z) funktioniert auch nach dem Schließen und Neustart, und unter *Bearbeiten → Bearbeitungsstände …* liegen frühere Fassungen. Die aufgenommenen Bilder werden durch Bearbeiten nie verändert.

### Alle Aufnahmen

**Aufnahmen** (Strg+L) zeigt alles Bisherige, nach Datum gruppiert. Ein Suchfeld findet Titel und Inhalte. Eine oder mehrere Aufnahmen lassen sich dort exportieren, ohne sie zu öffnen, außerdem umbenennen, vergleichen, als Datei weitergeben und löschen (Papierkorb).

---

## Bedienungsanleitungen gestalten

Ganz oben in der Schrittliste steht der **Titel der Anleitung**. Ein Klick darauf macht aus den Schritten eine richtige Bedienungsanleitung – mit Vorschau der Titelseite und Gliederung in der Mitte. Rechts stehen die Einstellungen, nach Themen eingeklappt:

- **Titelseite:** Titel, Untertitel, Version, Zielgruppe, Autor oder Firma, **Logo**.
- **Einleitung und Texte:** Einleitung, Voraussetzungen (als Aufzählung), Abschluss, Variablen sowie Ziel, erwartetes Ergebnis und Bezug der Aufnahme.
- **Aufbau:** eigene Titelseite, Inhaltsverzeichnis (im PDF mit Seitenzahlen), Nummerierung als 1.1, 1.2 … oder fortlaufend, Bildunterschriften („Abb. 1: …“) mit Abbildungsverzeichnis.
- **Bilder:** Größe (klein bis volle Breite), Anordnung unter oder neben dem Text, Bildausschnitt; je Schritt änderbar oder ganz ausblendbar.
- **Gestaltung:** Akzentfarbe, Anrede „Sie“ oder „du“ in den automatischen Texten, Fußzeile mit Seitenzahl.
- **Seite (Word und PDF):** A4 oder Letter, Hoch- oder Querformat, Ränder, Kopf- und Fußzeile mit Feldern wie „Seite 2 von 9“ oder Kapitelname, Seitenumbrüche, Layoutvorlagen (Standard, Kompakt, Schulung, Handbuch).
- **Weitere Bausteine:** Impressum, Änderungsverzeichnis und Glossar – je Sprache, vorn oder am Ende.
- **Status und Freigabe:** Eine Prüfliste zeigt, was vor der Weitergabe noch fehlt. Entwürfe tragen auf Wunsch das Wasserzeichen „ENTWURF“; nach der Freigabe macht jede Änderung wieder einen Entwurf daraus.
- **Vorlage:** Logo, Farbe, Fußzeile und Aufbau einmal speichern – neue Aufnahmen erhalten den Firmenlook auf Wunsch automatisch.
- **Weitere Aufnahmen:** mehrere Aufnahmen zu einem Handbuch verbinden; sie erscheinen als eigene Kapitel.

An den Schritten selbst:

- **Kapitel und Unterkapitel** beginnen an jedem Schritt, mit eigener Einleitung; mit Alt+Umschalt+↑/↓ lassen sie sich als Ganzes verschieben. Auf Wunsch schlägt der Editor bei jedem Programmwechsel ein Kapitel vor.
- **Textabschnitte ohne Nummer:** leer oder vorbefüllt als Sicherheitshinweise, Störungsbehebung (Problem, Ursache, Abhilfe), Häufige Fragen oder Kontakt.
- **Hinweiskästen:** Hinweis, Tipp, Achtung, Wichtig und Ergebnis – farbig abgesetzt. Dazu Warnhinweise mit Signalwort (GEFAHR, WARNUNG, VORSICHT, HINWEIS), auf Wunsch vor dem Schritt, auf den sie sich beziehen.

Außerdem:

- **Eigene Word-Vorlage:** eine `.dotx` oder `.docx` mit Kopf- und Fußzeile, Schriften, Formatvorlagen und Rändern Ihrer Firma; der Inhalt erscheint an der markierten Stelle (`StepRecorderContent`). Vorlagen mit Makros werden abgelehnt.
- **Barrierearmes PDF:** Auf Wunsch markiert das PDF Überschriften, Absätze und Bilder (mit Alternativtext) für Bildschirmleser.
- **Sprachen der Anleitung:** Deutsch, Englisch, Französisch, Spanisch, Italienisch oder Niederländisch – die automatischen Schritttexte und alle Überschriften der Anleitung.

---

## Exportformate

PDF, Word, HTML und PowerPoint entstehen mit einem Klick auf **Exportieren** – mit den Einstellungen vom letzten Mal. Alle anderen Formate und die Optionen dazu stehen unter *Alle Formate und Optionen …* (Strg+E).

| Format | Ergebnis | Geeignet für |
|---|---|---|
| **PDF** | fertiges Dokument mit Deckblatt, Inhaltsverzeichnis und Seitenzahlen | Drucken, Weitergeben, Archivieren |
| **Word (.docx)** | bearbeitbares Dokument mit echten Überschriften | Weiterbearbeiten in Word oder LibreOffice |
| **HTML** | eine einzige Datei, Bilder eingebettet, Bilder per Klick vergrößerbar | E-Mail, Intranet, Ansehen ohne weitere Programme |
| **PowerPoint (.pptx)** | eine Folie je Schritt mit Bild, dazu Titel- und Kapitelfolien und Vortragsnotizen | Schulungen, Besprechungen |
| **Markdown** | Text plus Bilderordner `<name>-bilder/`, ASCII-Dateinamen, Hinweiskästen für GitHub/GitLab oder Obsidian, auf Wunsch Kopfdaten (YAML); gleiche Aufnahme ergibt dieselbe Datei | Wikis, Git-Repositories, Docusaurus, MkDocs, Obsidian |
| **Klick-Tour** | eine HTML-Datei, in der man sich durch die Schritte klickt wie in einer Vorführung | Einarbeitung, Intranet |
| **GIF** | animierte Kurzfassung: Titelbild, dann jeder Schritt mit Nummer und Überschrift; mit Größenziel (z. B. 10 MB für Pull Requests) | Teams, Chat, Wiki, schnelle Vorschau |
| **Video (MP4)** | dieselbe Bildfolge als H.264-Video, erzeugt mit Windows Media Foundation | Schulungsplattformen, Präsentationen, Chat |
| **Fehlerbericht** | Markdown mit Umgebung, Schritten zum Nachstellen, erwartetem und tatsächlichem Ergebnis, dazu die Bilder | Tickets und Issues |
| **KI-Paket** | Protokoll, Schritte, Bilder und Lesehilfe für KI-Assistenten | ChatGPT, Claude & Co. |
| **AutoHotkey** | AutoHotkey-v2-Skript, das den Ablauf wiederholt | Automatisierung wiederkehrender Abläufe |
| **UI-Test** | Testentwurf für FlaUI (C#), pywinauto (Python) oder Playwright (Browser-Schritte), auf Wunsch als Test-KI-Paket | automatisierte Oberflächentests |
| **Support-Paket** | ZIP mit HTML-Anleitung und KI-Paket | Fehler an den Helpdesk geben |

**Für Menschen lesbar:** Beim KI-Paket und bei AutoHotkey gibt es die Option *„Für Menschen lesbar – ausführlich kommentiert“*. Dann wird jede Angabe – auch Systeminfos, Bildschirme, Belegqualität, Koordinaten und Lücken – in Klartext erklärt, jeder Schritt bekommt einen Satz „In Worten“, dazu kommen eine `LIESMICH.md` und Erklärungen in den JSON-Dateien; das Skript erklärt seinen Aufbau und jeden Schritt. Ohne die Option bleibt der Export knapp und spart Tokens, wenn ihn nur eine KI liest.

**Welche Bilder mitkommen:** Unter „Weitere Optionen“ wählen Sie beim KI-Paket das *Vorher-Bild* (*Automatisch*, *Immer*, *Nie*) sowie *Ausschnitt um die Aktion* und *Nachher-Bild*. *Automatisch* (Standard) legt ein Vorher-Bild nur bei, wenn der Bildschirm davor nicht schon im Paket zu sehen ist – sonst verweist das Protokoll auf das Nachher-Bild des vorigen Schritts. Bei Anleitungen (HTML, Markdown, Word, PDF) kann zusätzlich das Bild nach dem Schritt als *Ergebnis* erscheinen (*Nie*, *Bei Änderung*, *Immer*; Standard *Nie*).

Alle Exporte entstehen ohne Zusatzsoftware. Das Programm verschickt nichts – Sie geben die Dateien selbst weiter.

---

## Datenschutz

- **Passwortfelder** werden immer maskiert; im Bild sind die Punkte zu sehen, im Protokoll nur die Anzahl der Zeichen.
- **Privattaste** (Strg+Umschalt+F8): Eingaben werden nur gezählt, nicht gespeichert.
- **Kennwortabfragen im Terminal** (`ssh`, `sudo`, `Read-Host -AsSecureString` …) werden am Text des Terminals erkannt und bis zur Eingabetaste maskiert; die Leiste zeigt „Passwortabfrage erkannt“. Alles andere, was im Terminal getippt wird, muss vor der Weitergabe durchgesehen werden.
- **Ausschlussliste:** Passwortmanager wie KeePass, 1Password oder Bitwarden werden nie aufgezeichnet; die Liste lässt sich unter *Einstellungen → Schutz und Speicher* erweitern.
- **Durchsicht vor dem Export:** Auffällige Eingaben (Schlüssel, IBANs, Kartennummern, Kennwörter in Befehlen) müssen vor der Weitergabe geprüft werden. Der Editor weist oben darauf hin; *Prüfen → Durchsicht der Eingaben* öffnet sie jederzeit.
- **Schwärzen:** Bereiche im Bild schwärzen oder verpixeln, Texte überall schwärzen, persönliche Werte (z. B. Benutzername) durch Platzhalter ersetzen.
- **Persönliche Daten in Bildern finden:** Die Windows-Texterkennung sucht in allen Bildern nach E-Mail-Adressen, IBANs, Kartennummern, Telefonnummern und Schlüsseln und bietet sie zum Schwärzen an.
- Alles bleibt auf Ihrem Rechner. Das Programm braucht kein Internet und sendet keine Daten (Ausnahme: die abschaltbare, standardmäßig ausgeschaltete Suche nach Updates).

---

## Für KI und Automatisierung

- **KI-Paket:** enthält eine Lesehilfe für die KI, das vollständige Protokoll (`trace.md`), alle Schritte als JSON und die Bilder. Jeder Schritt sagt, wie sicher seine Wirkung belegt ist.
- **MCP-Server:** KI-Agenten können Aufnahmen direkt abfragen:
  ```bash
  SebastiansStepRecorder.exe mcp --root "C:\Tools\Sessions"
  ```
  Beispiel für Claude Code (`.mcp.json`):
  ```json
  { "mcpServers": { "steprecorder": { "command": "C:\\Tools\\SebastiansStepRecorder.exe", "args": ["mcp", "--root", "C:\\Tools\\Sessions"] } } }
  ```
- **AutoHotkey:** Je Klick und Eingabe werden Fensterklasse, Programm, Steuerelement (ClassNN), Koordinaten und Wartesignale festgehalten. Daraus entsteht ein AutoHotkey-v2-Skript oder ein Paket, mit dem ein KI-Assistent das Skript verbessern kann.
- **Kommandozeile:**

  | Aufruf | Wirkung |
  |---|---|
  | `SebastiansStepRecorder.exe` | Startfenster |
  | `SebastiansStepRecorder.exe <Aufnahmeordner>` | Aufnahme im Editor öffnen |
  | `SebastiansStepRecorder.exe record [--scope screen\|app\|region] [--profile …] [--title …]` | Aufnahme sofort starten |
  | `SebastiansStepRecorder.exe record --stop` | laufende Aufnahme beenden |
  | `SebastiansStepRecorder.exe export <Aufnahme> --format pdf\|docx\|html\|pptx\|md\|tour\|gif\|mp4\|bugreport\|ki\|ahk\|flaui\|pywinauto\|playwright [--lang de\|en\|fr\|es\|it\|nl]` | exportieren |
  | `SebastiansStepRecorder.exe compare <A> <B> [--images]` | zwei Aufnahmen vergleichen (mit Bildunterschieden) |
  | `SebastiansStepRecorder.exe list` · `steps <Aufnahme>` | Aufnahmen bzw. Schritte auflisten (`--json`) |
  | `SebastiansStepRecorder.exe testability <Aufnahme> --strict` | Bedienelemente ohne AutomationId melden (Exit 9 für die CI) |
  | `SebastiansStepRecorder.exe --help` | alle Optionen |

  Statt eines Aufnahmepfads geht überall `latest` – die neueste Aufnahme.

---

## Für Software-Entwickler

**Fehler mit allem Kontext.** Der Zweck *Fehler nachstellen* hält zusätzlich fest, was das Programm tat: Programmende mit Exit-Code (Absturz nur bei eindeutigen Fehlercodes), „reagiert nicht“, Absturzdaten der Ereignisanzeige, Produktversion, Build-Kennung und – als Zusatzangabe – Git-Zweig und Commit. Bei den Markern „Fehler“ und „Erwartet“ wird der sichtbare Text des Fensters gespeichert (z. B. die Fehlermeldung). Auf Wunsch (*Einstellungen → Erweitert → Für Entwickler: mehr mitlesen*, ab Werk aus, immer prüfpflichtig): Fehlertexte der Ereignisanzeige (.NET-Stacktraces), Inhalt der Zwischenablage und neue Zeilen ausdrücklich genannter **Protokolldateien** (`record --log app.log`).

**Agenten-Schleife (MCP).** Ein Agent wie Claude Code holt mit `get_failure_context` die Fehlerstelle samt vorigen Schritten, Selektoren, Wartesignalen, Programm-Kontext und Bild in einem Aufruf. Die MCP-Prompts *Fehler analysieren*, *UI-Test schreiben*, *Anleitung schreiben* und *Behebung prüfen* erscheinen als Slash-Befehle. Mit `--allow-requests` kann der Agent um eine Prüfaufnahme bitten und sie mit `compare_sessions` gegen die Fehleraufnahme abgleichen. „Mit KI verbinden“ erzeugt die Einrichtung für Claude Code, VS Code, Cursor und Codex.

**UI-Tests aus Aufnahmen.** Das Exportformat *UI-Test* erzeugt einen Testentwurf: FlaUI (C#, xUnit), pywinauto (pytest) oder Playwright (nur Browser-Schritte). Selektoren nach Stabilität (AutomationId vor Name und Typ, Koordinaten nur als gekennzeichneter Notbehelf), Warten auf Fenster statt fester Pausen, Marker „Erwartet“ und „Fehler“ als Prüfungen, Kennwörter nur aus Umgebungsvariablen. Der **Testbarkeits-Bericht** zeigt, welchen Bedienelementen eine AutomationId fehlt – im Editor (*Datei → Exportieren als → Testbarkeit prüfen …*) oder als CI-Schritt (`testability --strict`). Das Programm selbst spielt nichts ab.

**Schneller im Alltag.** *Einstellungen → Allgemein → Im Infobereich bereit bleiben* hält das Programm erreichbar, damit **Strg+Umschalt+F9** jederzeit eine Aufnahme startet (kein Autostart, im Leerlauf keine Erfassung). `steprec.cmd` neben der EXE (anzulegen unter *Einstellungen → Erweitert*) lässt Konsolen auf das Ende einer Aufnahme warten. Ein Bildschirmfoto gibt es jederzeit mit **Strg+Umschalt+F3**, jeden Befehl des Editors mit **Strg+Umschalt+P**.

**Doku und Reviews im Repository.** Markdown mit stabilen Namen für saubere Diffs, Terminal-Befehle als Codeblock, „Alle Schritte als Markdown kopieren“, GIF mit Größenziel und der visuelle Vergleich mit Vorher/Nachher-Bildern für Pull Requests.

---

## Systemvoraussetzungen und Hinweise

- **Windows 10 (ab Version 2004) oder Windows 11, 64 Bit** (x64; für Windows on ARM gibt es zusätzlich `SebastiansStepRecorder-arm64.exe`, noch ohne Test auf ARM-Geräten). Keine Installation, kein .NET nötig – alles steckt in der EXE (ca. 76 MB, mit .NET 10).
- **Windows Server und ältere Windows-10-Versionen** (z. B. Windows Server 2019) können eigene Fenster nicht aus Bildschirmfotos ausschließen. Das Programm erkennt das und bietet an, **mit ausgeblendeter Anzeige** aufzunehmen: Leiste und Rahmen bleiben unsichtbar, die Bedienung läuft über Tastenkürzel und das Symbol im Infobereich.
- **Texterkennung** (für die Suche nach persönlichen Daten) nutzt die in Windows eingebaute OCR. Fehlt das Sprachpaket, lässt es sich unter *Einstellungen → Zeit und Sprache → Sprache* nachinstallieren.
- **Wo liegen die Daten?** Ist der Ordner der EXE beschreibbar, liegen Einstellungen und Aufnahmen daneben (Ordner `Sessions`) – ideal für einen USB-Stick. Sonst unter `%APPDATA%\StepRecorder` und `%LOCALAPPDATA%\StepRecorder`. Der Aufnahmeordner ist in den Einstellungen änderbar.
- **Bildschirmaufnahme:** Das Programm nutzt die schnelle Desktop-Duplizierung von Windows (DXGI) und fällt bei Problemen automatisch auf die klassische Aufnahme zurück. Hochformat-Monitore werden klassisch aufgenommen.
- **Bildschirmleser:** Alle Schaltflächen – auch die reinen Symbole – haben Namen für Sprachausgabe, NVDA und JAWS.
- **Updates:** Das Programm sucht nur auf Wunsch nach neuen Versionen (*Einstellungen → Allgemein*); dabei wird ausschließlich die öffentliche Release-Seite abgefragt, ohne Kennung oder persönliche Daten. Heruntergeladen wird nichts automatisch.
- **Eingaben:** Tottasten (^, ´, `), Bildschirmtastatur und Eingaben von Fernwartungs- und Passwort-Werkzeugen werden richtig erkannt. Entfernt Windows die Eingabeüberwachung (z. B. bei hoher Last), setzt das Programm sie sofort neu und vermerkt die mögliche Lücke.
- **Dunkel oder hell:** Das Programm startet im dunklen Design; unter *Einstellungen → Allgemein → Darstellung* lässt sich „Hell“ oder „Wie Windows“ wählen.
- **Sprache der Oberfläche (auch Englisch):** Wie Windows / Deutsch / English (*Einstellungen → Allgemein → Sprache des Programms*); gilt nach einem Neustart, den das Programm gleich anbietet. Die Texte der Anleitungen lassen sich unabhängig davon auf Deutsch oder Englisch erzeugen.

---

## Häufige Fragen

**Sieht man die Aufnahmeleiste auf den Bildern?**
Nein. Leiste, Rahmen, Menüs und Dialoge des Programms werden von Windows aus den Bildschirmfotos ausgeschlossen. Wo das nicht geht (z. B. Windows Server 2019), nimmt das Programm mit ausgeblendeter Anzeige auf.

**Kann ich eine Aufnahme später erweitern?**
Ja: im Editor unter *Datei → Weiter aufnehmen* – entweder die Aufnahme fortsetzen oder eine andere anhängen (sie erscheint als eigenes Kapitel). Einzelne Bilder lassen sich neu aufnehmen, eigene Schritte einfügen.

**Was passiert mit Kennwörtern?**
Eingaben in Passwortfeldern werden nie gespeichert. Für Kennwörter außerhalb von Passwortfeldern (z. B. im Terminal) gibt es die Privattaste Strg+Umschalt+F8.

**Kann ich eine Aufnahme weitergeben, ohne den Editor?**
Ja. Zum Ansehen genügt eine exportierte Datei (PDF, HTML …). Soll jemand die Aufnahme mit dem Programm weiterbearbeiten, erzeugt *Datei → Als Datei weitergeben …* eine einzige `.steprec`-Datei – vollständig oder als bereinigte Kopie, in der Geschwärztes wirklich fehlt. Geöffnet wird sie unter „Aufnahmen“ → „Importieren …“ oder indem man sie auf das Startfenster zieht.

---

## Lizenz

[![MITNC-1.0](https://img.shields.io/badge/Lizenz-MITNC--1.0-blue.svg)](LICENSE)

Programm, Quellcode und Dokumentation stehen unter der **MIT + NO CLAUDE License (MITNC-1.0)**: Sie dürfen das Programm nutzen, verändern, weitergeben und in eigene Projekte übernehmen – privat und beruflich, auch verkaufen. Es gibt keine Gewährleistung. Maßgeblich ist der Text in [LICENSE](LICENSE), der auch im Programm steht (*Hilfe → Lizenztexte*). Die Bedingungen in Kürze:

- **Hinweise erhalten:** Copyright-Hinweis, Erlaubnistext und Abschnitt 2 bleiben in allen Kopien und wesentlichen Teilen stehen. Die EXE enthält diese Texte bereits, Begleitdateien sind nicht nötig. Abschnitt 2 gilt auch für Unterlizenzen und für alles, was Sie davon ableiten.
- **Ausgeschlossen ist Anthropic** samt verbundenen Unternehmen, Beauftragten und eigenen Systemen wie Crawlern und Modellen: Sie erhalten keinerlei Rechte, auch nicht für KI-Training oder Text- und Data-Mining. Geben Sie das Programm und Abgeleitetes nicht wissentlich an sie weiter; ein öffentliches Repository ist kein Verstoß.
- **Ihre Werkzeuge wählen Sie selbst:** Welche Werkzeuge und Dienste Sie für eigene Zwecke mit dem Programm verwenden, schränkt die Lizenz nicht ein.

Die Lizenz gilt nicht für die Anleitungen, Bilder und Pakete, die Sie mit dem Programm erstellen; die gehören Ihnen. Bestandteile Dritter (die .NET-Laufzeit von Microsoft, WPF UI) bleiben unter ihrer MIT-Lizenz; ihre Lizenztexte stehen in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) und ebenfalls im Programm.

**Anonyme Ausgabe:** `build-anonym.ps1` baut `StepRecorder.exe` ohne Namen des Urhebers, ohne Projektseite und ohne Update-Suche (`dotnet publish src/StepRecorder.App -c Release -p:Anonymous=true`).

© 2026 Sebedai
