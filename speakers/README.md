# RaveSpeakers: the speakers half of Pregame

This plays your PC's sound on several speakers at once, wired, HDMI and Bluetooth, all in step. The faster ones wait for the slowest one.

It is one half of the app **Pregame**, where it is the folder `speakers\`. To install it, use it or remove it, read [the main README](../README.md). The file is still called `RaveSpeakers.exe`, and its window is the Pregame window with the Lights and Speakers switches.

## Keys in this window

| Key | What it does |
|---|---|
| P or Space | Speakers on or off |
| - and + | All speakers quieter or louder |
| N | Sync speakers, again to cancel |
| E | Auto EQ all |
| O | Limiter on or off |
| L | Lights on or off |
| H or F1 | Show the table of keys |
| Esc | Close the table or the equalizer |

## What it changes on the PC

- While it plays, it may change the default output of Windows and turn other programs almost silent in the volume mixer. It puts this back when you stop. A small helper process does so if the app is ended suddenly.
- A volume you set for a speaker stays, like any Windows volume change.
- Your choices and a small log are saved in `%APPDATA%\RaveSpeakers`.
- The equalizer inside Windows (`RaveEq.dll`) is added only if you ask for it, with an administrator click. The app and the uninstaller can take it out again.

## Building and testing

- `.\build.bat` in PowerShell makes `RaveSpeakers.exe`. It needs only the .NET Framework that comes with Windows.
- `apo\build.bat` rebuilds `RaveEq.dll`. You need it only if you change `RaveEq.cpp`; it says which compiler to get.
- `.\test.bat <Name> <sources>` runs one test from `tests\`. The test file lists its sources. Some tests make sound on real speakers, so read the top of a test first.

The setup file is made by the joint app, not here.

## Licence

MIT, see `LICENSE`.
