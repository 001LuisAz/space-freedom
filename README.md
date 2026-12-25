# Space Freedom

A tiny Windows app that shows what is using your disk space, in plain words, and helps you free it.

- **Overview**: scans your drive and splits it into simple groups (Programs, Your files, App data, Caches...). Click a group or a colour in the bar to look inside.
- **Suggestions**: the easiest space to free, with one-click buttons.
- **Programs**: every installed program, biggest first, with what it does and an Uninstall button.
- **Safe deletes**: everything goes to the Recycle Bin first; empty it from the button at the top.

## Use it on another PC

1. Download **SpaceFreedom.exe** from this repository (click it, then the download button).
2. Double-click it. Nothing to install - works on Windows 10 and 11.
   For protected folders (like Windows Update downloads), right-click it and choose **Run as administrator**.

## Rebuild from the source

Uses the C# compiler that comes with Windows:

```
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe -nologo -target:winexe -optimize -out:SpaceFreedom.exe SpaceFreedom.cs UI.cs Know.cs
```
