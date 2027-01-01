# Redraw

Redraw is a Windows desktop app that converts a handwriting photo into mouse strokes. It fits the handwriting into a rectangle you choose on a drawing canvas, then lifts the mouse button between strokes.

![Redraw tracing 27 handwritten strokes in Microsoft Paint](docs/redraw-demo.gif)

*This demo shows Redraw under its earlier name, TracePen.*

## Download for Windows

**[Download Redraw.exe (v1.2.0)](https://github.com/curiosick0x2/redraw/releases/download/v1.2.0/Redraw.exe)** · [Release notes](https://github.com/curiosick0x2/redraw/releases/tag/v1.2.0)

Run the standalone executable on Windows with .NET Framework 4.x. No installer is required. The executable is unsigned. The same file is included in [dist/Redraw.exe](dist/Redraw.exe).

To check your download, run `Get-FileHash .\Redraw.exe -Algorithm SHA256` in PowerShell and compare the result with the SHA-256 value in the release notes.

## Build and test

Use PowerShell on Windows with the .NET Framework 4.x C# compiler and Windows Forms available. Run these commands from the repository root.

```powershell
.\build.ps1 -Test
.\build\Redraw.exe
```

For a build without tests, run `.\build.ps1`. The app has no third-party package dependencies.

## Draw on a canvas

1. Choose a brush in Paint or another app that draws with a left-button drag. Leave the canvas visible behind Redraw.
2. Open or paste an image in Redraw. You can also try the built-in sample. Drag over the source photo to crop it.
3. Choose **Dark ink**, **Blue pen only**, or **Light ink**. Raise **Sensitivity** for faint strokes or **Cleanup** for stray marks.
4. Enable **Show overlay** to see the detected lines in red. Use **Repair small gaps** for short breaks with aligned ends. Check the result with **Test strokes**.
5. Click **Select area**, drag a rectangle entirely within the canvas, then click inside the preview to start. Keep your mouse still.

**Press Esc to stop.** If playback is interrupted, keep the original canvas in place and use **Resume**. Redraw retries the interrupted stroke. Selecting a new area starts over.

Redraw uses real Windows mouse input. It stops if the target window loses focus or the pointer leaves the expected path. Some apps may block synthetic input. The brush in the drawing app determines color and width.

## Image processing

Redraw estimates paper brightness at two scales, filters noise, thins connected ink to centerlines and follows those lines through intersections. The stroke order is inferred from the image. It may differ from the order in which the handwriting was created.

Processing is local. The placement overlay uses a temporary screen capture in memory. Only use handwriting or artwork you have permission to reproduce.

## Tests

The test suites use synthetic images and a simulated pointer. They check image extraction, alignment, pen lifts, slow input, cancellation and basic UI interactions. The build and generated test images stay in the ignored `build` folder.
