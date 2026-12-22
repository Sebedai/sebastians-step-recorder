using System.Drawing;
using System.Runtime.CompilerServices;
using StepRecorder.Data;

namespace StepRecorder.Tests;

static class TestStartup
{
    /// <summary>Die Testklassen laufen gleichzeitig und legen eigene Bilder an: Liste der Bildformate vorher füllen (<see cref="ImageCodecs"/>).</summary>
    [ModuleInitializer]
    internal static void Prepare() { using var b = new Bitmap(1, 1); b.SavePng(Stream.Null); }
}
