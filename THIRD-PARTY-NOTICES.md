# Bestandteile Dritter / Third-party notices

`SebastiansStepRecorder.exe` enthält die .NET-Laufzeitumgebung, die Windows Presentation Foundation (WPF) und das Paket System.Speech (für das Diktat) von Microsoft. Sie stehen unter der MIT-Lizenz; sie behalten ihre eigenen Lizenzhinweise.

`SebastiansStepRecorder.exe` contains the .NET runtime, Windows Presentation Foundation (WPF) and the System.Speech package (for dictation) by Microsoft. They are licensed under the MIT License and keep their own notices.

```
The MIT License (MIT)

Copyright (c) .NET Foundation and Contributors

All rights reserved.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## WPF UI (Oberfläche / user interface)

Die Fluent-Steuerelemente, Farben und die Windows-11-Fenster (Mica, Titelleiste) kommen aus der Bibliothek
[WPF UI](https://github.com/lepoco/wpfui) (Pakete `WPF-UI` und `WPF-UI.Abstractions`, Version 4.3.0). WPF UI enthält
seinerseits Teile der folgenden Projekte, ebenfalls unter der MIT-Lizenz.

The Fluent controls, colours and Windows 11 windows (Mica, title bar) come from the library
[WPF UI](https://github.com/lepoco/wpfui) (packages `WPF-UI` and `WPF-UI.Abstractions`, version 4.3.0). WPF UI in turn
contains parts of the following projects, also under the MIT License:

- sbaeumlisberger/VirtualizingWrapPanel – Copyright (c) 2019 S. Bäumlisberger
- microsoft/fluentui-system-icons (Schrift / font “Fluent System Icons”) – Copyright (c) 2020 Microsoft Corporation
- microsoft/microsoft-ui-xaml – Copyright (c) Microsoft Corporation. All rights reserved.
- dotnet/wpf – Copyright (c) .NET Foundation and Contributors (Lizenztext oben / licence text above)

```
MIT License

Copyright (c) 2021-2025 Leszek Pomianowski and WPF UI Contributors. https://lepo.co/

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

Für VirtualizingWrapPanel, Fluent System Icons und microsoft-ui-xaml gilt derselbe Lizenztext mit dem jeweils oben
genannten Copyright-Vermerk.

The same licence text applies to VirtualizingWrapPanel, Fluent System Icons and microsoft-ui-xaml, each with the copyright
notice given above.
