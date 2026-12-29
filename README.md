# Pregame

Pregame is a Windows app for a party at home. It has two main switches:

- **Lights** draws a full-screen light show, for a projector or any screen, that follows the music.
- **Speakers** plays your PC's sound on several speakers at once (wired, HDMI and Bluetooth), all in step.

Use either one or both. Some files carry earlier names: `RaveScreen.exe` is the lights and `speakers\RaveSpeakers.exe` is the window with the switches.

## What you need

- 64-bit Windows 10 (version 2004 or newer) or Windows 11.
- A graphics card with OpenGL 3.3 and its maker's driver.
- To build: only the .NET Framework that comes with Windows.
- The Microsoft Visual C++ 2015-2022 runtime (x64), which `onnxruntime.dll` uses to read the beat.

## Build it

In PowerShell, in this folder:

```
.\build.bat
cd speakers
.\build.bat
```

Then start `speakers\RaveSpeakers.exe`.

To make a setup file (needs Python):

```
python installer\build_pack.py --out <folder> --no-music
```

It takes the Visual C++ runtime files from the building PC and writes `Pregame-Setup.exe`. It asks git which files are in the folder, so run it in a git clone. The setup installs for you only and needs no administrator. The file is not signed, so Windows may warn you.

`RaveEq.dll` is in the repository already built. `speakers\apo\build.bat` rebuilds it and says which compiler to get.

## Use it

1. Plug in the screen and speakers. Pair Bluetooth speakers in Windows settings first.
2. Open Pregame. Under **Add a speaker**, press each speaker you want.
3. Make the room quiet, take earphones off, and press **Sync speakers**. The microphone measures how late each speaker is.
4. Switch **Speakers** on and start your music.
5. Switch **Lights** on. In the lights, press **1**, **2** or **3** to pick the screen, and **F** for full screen. Press **H** to see every key. The show is a normal window with its own taskbar button: Alt+Tab, minimise and Win+Shift+arrow keys work.

The lights flash. Do not use them near anyone who is sensitive to flashing light. **Left** and **Right** limit the flashes a second, down to off.

## What it does to your PC

**Sound.** While the speakers play, Pregame may change the default output of Windows and turn other programs almost silent in the volume mixer, so you do not hear them twice. It puts this back when you stop.

**Audio add-on (optional).** An equalizer on the slowest speaker adds delay. **Remove that delay** puts the equalizer inside Windows' own sound engine with a small add-on, `RaveEq.dll`.

- Windows asks for administrator permission once, for the speakers in use at that moment. A speaker you add later needs its own click.
- All sound stops for a few seconds.
- Windows may need a setting changed to accept the add-on, because Microsoft has not signed it. Pregame asks you first. With that setting, other programs could add unsigned sound add-ons too.
- **Take it out of Windows** undoes it.

**Microphone.** **Sync speakers** and **Auto EQ for all** play test sounds and listen with the microphone. **Microphone mode** lets the lights hear the room. Microphone mode records and saves nothing.

**Another computer.** **Send my sound** (or **Pregame Send**) sends one computer's sound to the lights on another over your home network (UDP port 47821, encrypted). The first computer to ask is trusted. On the sending computer, "Start with Windows" is on by default once you have opened that window; you can untick it there.

**DJ start.** On a computer you mark as the laptop, it switches to a performance power plan and asks the programs you tick to close. Switching it off puts both back.

**Settings** are kept in `%APPDATA%\Pregame`.

## Music (needs your own Google key)

Music copies song folders from one computer to another through your own Google Drive and adds them to rekordbox there. It changes rekordbox's library, after making a backup.

This copy has no Google key, so Music is **hidden**. The Music button appears only when `rclone.exe` and `google-key.json` are both in place. To set it up:

1. In Google Cloud, make a project, turn on the Google Drive API and make an OAuth client of the type **Desktop app**. Google may ask you to set up the consent screen first.
2. Download the client's JSON file and save it as `music\google-key.json` (a folder `music` next to `speakers`).
3. Put `rclone.exe` from [rclone.org](https://rclone.org/) in the same `music` folder.
4. Start Pregame again.

For a setup file with Music, give `build_pack.py` `--rclone <rclone.exe> --google-key <key file>` in place of `--no-music`. It accepts only rclone 1.76.1 for 64-bit Windows.

Keep your key out of git. Your sign-in is saved in `.pregame\rclone.conf` in your user folder.

## Removing it

If you installed it with the setup file: in Windows settings, open Apps, find Pregame and choose Uninstall. It removes the app and its settings, and keeps files you added to its folder. If the equalizer is inside Windows, the uninstaller takes it out first and Windows asks for administrator permission.

If you built it yourself and added the audio add-on, press **Take it out of Windows** before you delete the folder.

## Licences and other people's work

- Pregame's own code is under the MIT licence, in `LICENSE` (and `speakers\LICENSE` for the speakers part). The files below are other people's and keep their own licences.
- `beat.onnx` is the small model of [Beat This!](https://github.com/CPJKU/beat_this), converted to ONNX. MIT licence, in `licences\beat-this-LICENSE.txt`. Its authors note that some of the files it was trained on are copyrighted.
- `onnxruntime.dll` is [ONNX Runtime](https://github.com/microsoft/onnxruntime) 1.22.1. MIT licence, in `licences\onnxruntime-LICENSE.txt`. What it contains from others is listed in `licences\onnxruntime-ThirdPartyNotices.txt`.
- The letters are [Archivo](https://github.com/Omnibus-Type/Archivo). SIL Open Font License 1.1, in `licences\Archivo-OFL.txt`.
- `speakers\native\e_sqlcipher.dll` is SQLCipher, from the SQLitePCLRaw package. Its licences are in `speakers\native\licences.txt`, with the Apache 2.0 text in `licences\e_sqlcipher-Apache-2.0.txt`.
- `RaveEq.dll` is built with [LLVM-MinGW](https://github.com/mstorsjo/llvm-mingw) and has parts of the MinGW-w64 runtime in it. Their notices are in `licences\mingw-w64-runtime.txt`.
- `rclone` is not in the repository. It has its own MIT licence, in `installer\rclone-LICENSE.txt`.

rekordbox, Google Drive and Windows are the names of their owners' products. Pregame is not made or endorsed by them.
