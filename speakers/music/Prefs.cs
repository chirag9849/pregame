// Prefs: carries his keyboard shortcuts and rekordbox settings from his PC to his laptop, in one small file.
// Only what is listed here travels: screen, sound card, speed, volume and sign-in settings stay where they are.
// A setting changed only on the laptop stays; one changed on both is asked about.
// Sending only reads. How new songs are analysed never travels: Analyse sets it, on the computer it runs on.
// Nothing here waits or starts a program. The sounds are megabytes, so call it off the window's thread.
// csc needs System.Web.Extensions.dll and System.Xml.Linq.dll.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Xml;
using System.Xml.Linq;

namespace RaveSpeakers
{
    sealed class PrefsQuestion { public string Unit; }

    sealed class PrefsResult
    {
        public string Stop;              // one sentence for him when nothing was done
        public bool FirstRun;
        public int Changed;              // settings, files and sampler slots taken from the PC (or put back)
        public readonly List<PrefsQuestion> Questions = new List<PrefsQuestion>();
        public List<string> Skipped = new List<string>();            // a sentence for each PC sampler sound left behind
    }

    sealed class PrefsSlot { public Dictionary<string, string> Track; public string Wav; }

    sealed class PrefsPack                                           // the file that travels
    {
        public int Version;
        public string From;                                          // hash of the sending computer's name
        public Dictionary<string, string> Settings, Play, Files;     // Files: fixed name to base64
        public List<PrefsSlot> Slots;
        public List<string> Skipped;
    }

    static class Prefs
    {
        const string Main = "rekordbox3.settings", PlayFile = "PlaySettings.xml", SamplerFile = "SamplerSettings1.xml";
        const long Limit = 64 << 20;                                 // his samples are about 12 MB
        // Export's Stop when this computer has no rekordbox: nothing to tell him. Any other Stop is for him to read.
        public const string NoRekordbox = "There are no rekordbox settings on this computer.";
        const string Effects = "FxUnitSettings7.xml";               // the effects chosen right now, new every evening

        // Each computer has its own of these three. High is rekordbox's "Use high precision BeatGrid analysis": which of the others counts.
        const string High = "HighPrecisionBeatAnalyze", Mode = "trackAnalysisMode", Precise = "trackHiPrecisionBeatAnalysisMode";
        // rekordbox's numbers stand only here. Precise was measured on 7.3.0 with High on, where Mode stays 0; its third choice, Auto, was not.
        // With High off nothing was measured: that Mode counts then, and its 0, are NOT CONFIRMED. A mode without a number cannot be chosen.
        internal static readonly Dictionary<string, Dictionary<string, string>> Numbers = new Dictionary<string, Dictionary<string, string>>
        {
            { Mode, new Dictionary<string, string> { { "Normal", "0" } } },
            { Precise, new Dictionary<string, string> { { "Normal", "0" }, { "Dynamic", "1" } } }
        };

        // Once sent and no longer: a PC with an older Pregame still sends them. What leaves MainKeys comes here, or its whole file is refused.
        static readonly string[] Retired = { High, Mode, Precise, "StemWaveformDisplay" };

        static readonly HashSet<string> MainKeys = new HashSet<string>((
            "ColorType,showPreviewCue,showBpmSyncRate,WholeWaveType,allowAutoMemoryCue,AutoDetectCue,DetectCue," +
            "AutoDetectCueType,language,multiBpmSyncMode,DeckQuantizeMode,InputQuantizeBeat,HotCueQuantizeBeat," +
            "LoopQuantizeBeat,ReverseQuantizeBeat,showTooltips,useLinkMonitor,enableKeyAnalysis," +
            "writeKeyInTag,bridgeConvertiTunesGrouping,bridgeExportBeatGrid,create320x320Artwork,deletePlaylistTracks," +
            "hotCueAutoLoad,adjustBeatGrid,adjustCuePoints,showItune,showExplore,showHCBL,showRbXml,showpalette,autoReExport," +
            "importHistory,writeMytag,AutoAnalysis,CacheTrackList,HotCueColorType,ColorThemeMode,MixerMode,SmartCfxPreset," +
            "FaderForSmartFader,EffectorReleaseFxUnitNum,EffectorReleaseFxOnCfx,EffectorCFxOnSampler,SamplerSlotIs16," +
            "DeckQuantize,SequencerQuantize,SamplerColorType,VelocityCurve,ShowOriginalKey,HotCueSampler,AutoCueLeveldB," +
            "AutoCueEnableDeck1,DeckJogSpeed,jogSamplerMode,JogAntiDriftSetting,JogStartTime,Player0_MasterTempo," +
            "JogCutterHalveSpeed,JogCutterThresholdBpmToHalve,JogCutterJumpLastCue,AutoCueEnableDeck2,Player1_MasterTempo," +
            "AutoCueEnableDeck3,Player2_MasterTempo,AutoCueEnableDeck4,Player3_MasterTempo,EqualizerMode,ChFaderCurve," +
            "CrossFaderCurve,EqualizerType,DeckJogIndicator,SendReturnFxEnabled,ExportBeatJump,AutoGain,SmartCueEnabled," +
            "selectMetronome,Player1_Quantize,InputQuantizeStatus,HotCueQuantizeStatus,LoopQuantizeStatus," +
            "ReverseQuantizeStatus,Player2_Quantize,RzxBarType,BigBeat,BeatCountDisplayMode,BeatCountDisplayStyle," +
            "MixPointLinkShowBeatGrid,MixPointLinkShowBeatGridWhenZoomOut,Player3_Quantize,Player4_Quantize," +
            "MixPointLinkShowTimeScale,MixPointTypeDeult,MixPointAutoChanged,DrawLoopArea,Player0_TimeMode,BeatSyncType," +
            "Player1_TimeMode,Player2_TimeMode,Player3_TimeMode,ShowTitleToDrumSwapSlot,showPhrase,showPhraseFull," +
            "showPhraseNameAlways,showVocalZoom,showVocalWhole,PadFxColorROLL,PadFxColorSWEEP,PadFxColorFLANGER," +
            "PadFxColorV.BRAKE(RFX),PadFxColorECHO,PadFxColorREVERB,PadFxColorECHO(RFX),PadFxColorTRANS,PadFxColorCRUSH," +
            "PadFxColorFILTER LFO,PadFxColorBACKSPIN(RFX),PadFxColorMT DELAY,PadFxColorDUB ECHO,PadFxColorSPACE," +
            "PadFxColorSLIP LOOP,PadFxColorREV ROLL,PadFxColorDELAY,PadFxColorSPIRAL,PadFxColorPHASER,PadFxColorROBOT," +
            "PadFxColorSLIP ROLL,PadFxColorUP ECHO,PadFxColorDOWN ECHO,PadFxColorREV DELAY,PadFxColorPAN,PadFxColorCHORUS," +
            "PadFxColorNOISE LFO,PadFxColorPITCH,PadFxColorHPF,PadFxColorLPF,PadFxColorNOISE(CFX),PadFxColorGATE COMP," +
            "PadFxColorBPF ECHO,PadFxColorNOISE(RMX),PadFxColorSPIRAL UP,PadFxColorREVERB UP,PadFxColorHPF ECHO," +
            "PadFxColorLPF ECHO,PadFxColorCRUSH ECHO,PadFxColorSPIRAL DOWN,PadFxColorREVERB DOWN,RecSilenceLevelThreshold," +
            "RecordTrigger,RecStopTrigger,RecAutoTrackSplit_ExportMode,RecSilenceDurationThreshold,RecLevelNormalize," +
            "RecAutoImport,RecTrackInfoInputWizard,DeckLoadMode,WaveTypeFull,AutoMixRepeatMode,AutoMixRandomMode," +
            "kAutoMixRemovePlayedTrack,AutoMixBeforeTriggerEndTimeMs,kAutoMixCrossfadeRate,kAutoMixCrossfadeTiming," +
            "KuvoLiveRecLinkage,showSoundCloud,showBeatport,showTidal,showSpotify,showAppleMusic,MixPointLinkEnable," +
            "importPublic,AppleMusicExplicitPlayEnable,TrackAnalysisSettingsEmbedding,showPlaylistAllTracks,showPlaylistSearch," +
            "showSearchMobile,showAdvancedRelatedTracks,showTrackSuggestion,showInflyte,showCloudDirectPlay,scrollModeCenter," +
            "trackAnalysisSettingsBpm,trackAnalysisBpmRange,trackAnalysisSettingsSongStruct," +
            "trackAnalysisSettingsVocalDetect,trackAnalysisSettingsNetworkAnalysis,showPlaylistTrackNum,showAllItunesPlaylist," +
            "ActiveLoopPlayEnabled,TrafficLightRange,EnabledInlineEditWithDblClick," +
            "KeyStringSetting,ContextMenu,AutoBeatLoop,ResetMuteSoloStatusOnLoaded,AutoPlay,DeckMemoryCueCallLock,playedTime," +
            "WaveClickPlayEnabled,OverwriteSyncList,AutoRelocateSelectMusicFolder,AutoRelocateSelectMovieFolder," +
            "AutoRelocateSelectDesktopFolder,AutoRelocateSelectUserFolder,performaceKeyMapping,HeadRoomLevel," +
            "RecAutoTrackSplit_PerformanceMode,StreamingCollectionAutoDeleteOnlyListen,LoopCue,LoopCueCount,FirstCue," +
            "OverwriteCue,WriteComment,ShouldUseRecommendedSmartFaderCurve,PartInstDoublesDirection,JogRingColor," +
            "PadEditor Assign,JogIllumination,SlipFlashMode,SlipBlinkMode,FaderStart,CrossFaderReverse,LevelMeter," +
            "BackSpinLength,JogLedBrightness,JogDisplayMode,JogDispBeatScalerIsOn,JogDispArtWorkIsOn,JogDispTimeMode," +
            "CrossFaderCutLag,JogDispBrightness,MixerOledBrightness,TakeoverEqPartIso,AutoInstantDoubles,DeckLoadLock," +
            "DeckLoadingStartPosition,SamplerPanelAutoOpen,CueAnalysisPlaylist,DeckNeedleLock,SequencerQuantizeStatus," +
            "DeckQuantizeInOneGo,MaxHotCueNumber,MaxMemoryCueNumber,DrumSwapSlotLoadLock,DrumCaptureStem," +
            "SmartCfxPresetPosition,SamplerLoadLockAtLoadedSlot,SlicerCaptureSaveBank,ShouldLoopCaptureIfEmptySlot," +
            "SequenceLoadAutoPlay,MixPointLinkBpmSyncAutoChange,SamplerLoadLock,ColorTypeV600,SpotifyPreferredAudioQuality"
            ).Split(','));

        // the rest of PlaySettings.xml is live state (tempo slider, cue times), which stays
        static readonly HashSet<string> PlayKeys = new HashSet<string>(
            "TempoRange,VirtualDeckRpm,Vinyl,BrakeValue,StartValue,CrossFaderAssign".Split(',')
            .SelectMany(k => new[] { k + "0", k + "1", k + "2", k + "3" }));

        static readonly string[] FileNames =
        {
            "PadFxSettings.xml", "MFXSettings.xml", "EditSettings.xml", "GrooveCircuitSettings.xml",
            Effects, "MidiMappings/DDJ-FLX4.midi.csv"
        };

        // a shortcut set he makes himself gets a new number, so these go by their pattern
        static readonly Regex Mapping = new Regex(@"^KeyMappings/rekordbox_[0-9]{13}\.mappings\z");

        static readonly string[] SlotFields = "idx,name,length,samplingrate,loop,gate,mt,sync,gain,offsetms".Split(',');

        internal static Func<bool> Running = () => { try { return Library.Running() != null; } catch (IOException) { return true; } };
        internal static Func<string> Computer = () => Environment.MachineName;
        internal static Action<string> Writing = path => { };        // told before every write: the tests watch it

        public static PrefsResult Export(string rekordboxFolder, string outFile)
        {
            return Plainly(() => Send(rekordboxFolder, outFile));
        }

        static PrefsResult Send(string rekordboxFolder, string outFile)
        {
            var result = new PrefsResult();
            if (!File.Exists(At(rekordboxFolder, Main))) return Stopped(NoRekordbox);
            string main = Text(Load(rekordboxFolder, Main));
            int version = Version(main);
            if (version == 0) return Stopped("The rekordbox settings on this computer do not say which version they are. " +
                "Open rekordbox once, close it, then try again.");
            var pack = new PrefsPack
            {
                Version = version, From = Hash(Computer()),
                Settings = Values(main, MainKeys),
                Play = Values(Text(Load(rekordboxFolder, PlayFile)), PlayKeys),
                Files = new Dictionary<string, string>(), Slots = new List<PrefsSlot>(), Skipped = result.Skipped
            };
            string mappings = At(rekordboxFolder, "KeyMappings");
            var names = FileNames.Concat(!Directory.Exists(mappings) ? new string[0] : Directory.GetFiles(mappings)
                .Select(f => "KeyMappings/" + Path.GetFileName(f)).Where(n => Mapping.IsMatch(n)).ToArray());
            foreach (string name in names)
            {
                byte[] content = Load(rekordboxFolder, name);
                if (content != null) pack.Files[name] = Convert.ToBase64String(content);
            }

            var set = SamplerSet(Sampler(Load(rekordboxFolder, SamplerFile)), false);
            // the 64 KB kept back is for the sentences about what stayed behind
            long room = Limit - (1 << 16) - Encoding.UTF8.GetByteCount(Json().Serialize(pack));
            foreach (XElement track in set == null ? new XElement[0] : set.Elements("Track").ToArray())
            {
                byte[] sound = Sound(track);
                Dictionary<string, string> fields = Fields(track);
                long size = sound == null ? 0 : (sound.Length + 2L) / 3 * 4 + 30 + Encoding.UTF8.GetByteCount(Json().Serialize(fields));
                string why = sound == null || !IsWav(sound) ? "is missing or is not a WAV file"
                    : size > room ? "is too big to carry" : null;
                if (why != null)
                    result.Skipped.Add("The sampler sound \"" + (string)track.Attribute("name") + "\" " + why + ", so it was left out.");
                else
                {
                    pack.Slots.Add(new PrefsSlot { Track = fields, Wav = Convert.ToBase64String(sound) });
                    room -= size;
                }
            }
            byte[] bytes = Encoding.UTF8.GetBytes(Json().Serialize(pack));
            if (bytes.Length > Limit) return Stopped("The settings are too big to carry.");
            Write(outFile, bytes);
            return result;
        }

        // How rekordbox analyses new songs on this computer: "Normal", "Dynamic" or "Auto", "" when that is not known, null without
        // settings that can be read. can: what Analyse can set here.
        public static string Analysis(string rekordboxFolder, out string[] can)
        {
            can = new string[0];
            try
            {
                byte[] main = Load(rekordboxFolder, Main);
                if (main == null) return null;
                Dictionary<string, string> values = Values(Text(main), null);
                string key = Counts(values), now;
                if (key == null) return "";
                can = Numbers[key].Keys.ToArray();
                return values.TryGetValue(key, out now) ? Numbers[key].FirstOrDefault(n => n.Value == now).Key ?? "" : "";
            }
            catch (Exception) { return null; }
        }

        // The key that rekordbox goes by, or null when High does not say.
        static string Counts(Dictionary<string, string> values)
        {
            string high;
            values.TryGetValue(High, out high);
            return high == "1" ? Precise : high == "0" ? Mode : null;
        }

        // Songs analysed already are left alone. ourFolder: not the one of Import, whose Undo takes the newest backup there.
        public static PrefsResult Analyse(string rekordboxFolder, string ourFolder, string mode)
        {
            return Plainly(() =>
            {
                if (Running()) return Stopped("rekordbox is open. Close it, then try again.");
                byte[] main = Load(rekordboxFolder, Main);
                if (main == null) return Stopped(NoRekordbox);
                string key = Counts(Values(Text(main), null)), number;
                if (key == null || !Numbers[key].TryGetValue(mode, out number))
                    return Stopped("Pregame does not know yet how to set " + mode + " in this rekordbox, so nothing was changed.");
                var merge = new Merge { Result = { FirstRun = true } };
                var output = new Dictionary<string, byte[]>();
                Keys(Main, Text(main), "", new Dictionary<string, string> { { key, number } }, merge, output);
                string stop = Change(rekordboxFolder, ourFolder, new Dictionary<string, byte[]> { { Main, main } }, output, () => { });
                return stop == null ? merge.Result : Stopped(stop);
            });
        }

        // What is not in conflict is written at once; the questions wait, and come again until they are answered.
        // answers: unit of a question asked before, to true (take the PC's) or false (keep the laptop's)
        public static PrefsResult Import(string rekordboxFolder, string inFile, string ourFolder,
            IDictionary<string, bool> answers = null)
        {
            return Plainly(() => Apply(rekordboxFolder, inFile, ourFolder, answers));
        }

        static PrefsResult Apply(string rekordboxFolder, string inFile, string ourFolder, IDictionary<string, bool> answers)
        {
            if (Running()) return Stopped("rekordbox is open. Close it, then try again.");
            var had = new Dictionary<string, byte[]>();             // the laptop's files, each read once; null: none
            Func<string, byte[]> old = name =>
            {
                byte[] bytes;
                if (!had.TryGetValue(name, out bytes)) had[name] = bytes = Load(rekordboxFolder, name);
                return bytes;
            };
            int here = Version(Text(old(Main)));
            if (here == 0)
                return Stopped("This laptop has no rekordbox settings yet. Open rekordbox once, close it, then try again.");
            PrefsPack pack = Unpack(inFile);
            if (pack == null) return Stopped("The settings file from the PC is missing, damaged or not ours, so nothing was changed.");
            if (pack.From == Hash(Computer()))
                return Stopped("These settings were saved on this computer, so there is nothing to bring over.");
            if (pack.Version / 100 != here / 100)
                return Stopped(string.Format("The PC has rekordbox {0}.{1} and this laptop has {2}.{3}. Update rekordbox on " +
                    "the {4}, open it once, then try again.", pack.Version / 10000, pack.Version / 100 % 100, here / 10000,
                    here / 100 % 100, here < pack.Version ? "laptop" : "PC"));

            string stateFile = Path.Combine(ourFolder, "last-applied.json");
            var merge = new Merge { Answers = answers ?? new Dictionary<string, bool>() };
            merge.Result.FirstRun = !File.Exists(stateFile);
            merge.Result.Skipped = pack.Skipped;
            if (!merge.Result.FirstRun) merge.Last = Applied(stateFile);

            var output = new Dictionary<string, byte[]>();           // name in the rekordbox folder, new content
            var samples = new Dictionary<string, byte[]>();          // path in our folder, sound
            Keys(Main, Text(old(Main)), "setting:", pack.Settings, merge, output);
            Keys(PlayFile, Text(old(PlayFile)), "play:", pack.Play, merge, output);

            foreach (var file in pack.Files)
            {
                string laptop = old(file.Key) == null ? null : Convert.ToBase64String(old(file.Key));
                if (merge.Take("file:" + file.Key, laptop, file.Value))
                    output[file.Key] = Convert.FromBase64String(file.Value);
            }

            XDocument sampler = Sampler(old(SamplerFile));
            bool slots = false;
            foreach (PrefsSlot slot in pack.Slots)
            {
                XElement set = SamplerSet(sampler, false);
                XElement mine = set == null ? null
                    : set.Elements("Track").FirstOrDefault(t => (string)t.Attribute("idx") == slot.Track["idx"]);
                byte[] sound = Convert.FromBase64String(slot.Wav);
                if (!merge.Take("slot:" + slot.Track["idx"], mine == null ? null : SlotValue(Fields(mine), Sound(mine)),
                    SlotValue(slot.Track, sound))) continue;

                // named by content: no name from the incoming file, and a sound is never written over
                string wav = Path.GetFullPath(Path.Combine(ourFolder, "samples", Hash(slot.Wav).Substring(0, 24) + ".wav"));
                if (!File.Exists(wav)) samples[wav] = sound;
                var track = new XElement("Track", SlotFields.Where(f => slot.Track.ContainsKey(f))
                    .Select(f => new XAttribute(f, slot.Track[f])), new XAttribute("url", wav.Replace('\\', '/')));
                if (mine != null) mine.ReplaceWith(track);
                else SamplerSet(sampler, true).Add(track);
                slots = true;
            }
            if (slots)
            {
                var bytes = new MemoryStream();
                using (var writer = XmlWriter.Create(bytes, new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true }))
                    sampler.Save(writer);
                output[SamplerFile] = bytes.ToArray();
            }

            foreach (var file in samples) Write(file.Key, file.Value);
            string stop = Change(rekordboxFolder, ourFolder, output.Keys.ToDictionary(n => n, old), output,
                () => Write(stateFile, Encoding.UTF8.GetBytes(Json().Serialize(merge.Last))));
            return stop == null ? merge.Result : Stopped(stop);
        }

        // Puts the last backup back, after backing up what is there now, so a second Undo brings that back.
        // What was applied stays remembered, so the next import does not redo it.
        public static PrefsResult Undo(string rekordboxFolder, string ourFolder)
        {
            return Plainly(() => PutBack(rekordboxFolder, ourFolder));
        }

        static PrefsResult PutBack(string rekordboxFolder, string ourFolder)
        {
            if (Running()) return Stopped("rekordbox is open. Close it, then try again.");
            string root = Path.Combine(ourFolder, "backup");
            string last = !Directory.Exists(root) ? null : Directory.GetDirectories(root)
                .Where(d => File.Exists(Path.Combine(d, "new.txt"))).OrderBy(d => d, StringComparer.Ordinal).LastOrDefault();
            if (last == null) return Stopped("There is nothing to undo.");
            string list = Path.Combine(last, "new.txt");
            var wanted = Directory.GetFiles(last, "*", SearchOption.AllDirectories)
                .Where(f => f != list && !f.EndsWith(".new")).Select(f => f.Substring(last.Length + 1))
                .ToDictionary(n => n, n => Load(last, n));
            foreach (string name in File.ReadAllLines(list).Where(n => n.Length > 0))
                wanted[name] = null;                                 // a file the import itself created
            Func<string, bool> settings = n => n == Main || n == PlayFile;
            var now = wanted.Keys.ToDictionary(n => n, n => settings(n) ? Load(rekordboxFolder, n) : Read(At(rekordboxFolder, n)));
            foreach (string name in now.Keys.ToArray())
            {
                if (settings(name) && now[name] != null && wanted[name] != null)     // one the import made just goes
                    wanted[name] = Carried(name, now[name], wanted[name]);
                if (Same(now[name], wanted[name])) wanted.Remove(name);
            }
            string stop = Change(rekordboxFolder, ourFolder, now, wanted, () => { });
            return stop == null ? new PrefsResult { Changed = wanted.Count } : Stopped(stop);
        }

        // Only what travels goes back into a settings file: its sound card and sign-in may be newer than the backup.
        static byte[] Carried(string file, byte[] now, byte[] was)
        {
            HashSet<string> keys = file == Main ? MainKeys : PlayKeys;
            Dictionary<string, string> back = Values(Text(was), keys);
            foreach (string added in Values(Text(now), keys).Keys.Where(k => !back.ContainsKey(k)).ToArray()) back[added] = null;
            var output = new Dictionary<string, byte[]>();
            Keys(file, Text(now), "", back, new Merge { Result = { FirstRun = true } }, output);
            byte[] bytes;
            return output.TryGetValue(file, out bytes) ? bytes : now;
        }

        // The one way the rekordbox folder is changed. had: what is there now, next: what goes there; null is no file.
        // Back up, write, then done(). On any trouble, or rekordbox opening in between, every file is put back.
        static string Change(string folder, string ourFolder, Dictionary<string, byte[]> had,
            Dictionary<string, byte[]> next, Action done)
        {
            const string opened = "rekordbox was opened in between. Close it and press again.";
            string list = null;
            try
            {
                if (next.Count > 0) list = Backup(ourFolder, had, next.Keys);
                if (Running()) throw new InvalidDataException(opened);   // it would write its old values back on closing
                foreach (var file in next) Place(At(folder, file.Key), file.Value);
                if (Running()) throw new InvalidDataException(opened);
                done();
                if (list != null) Prune(ourFolder);
                return null;
            }
            catch (Exception e)
            {
                bool stuck = false;
                foreach (string name in next.Keys)                 // the one that failed too: it can be gone
                    try
                    {
                        string path = At(folder, name);
                        if (!Same(Read(path), had[name])) Place(path, had[name]);
                    }
                    catch (Exception) { stuck = true; }
                if (stuck) return "Some settings could not be put back. Close rekordbox, then press Undo. They are kept in " +
                    Path.Combine(ourFolder, "backup") + ".";
                // nothing is changed, so this backup is not one to undo
                if (list != null)
                    try { Place(list, null); }
                    catch (Exception) { }
                return Sentence(e);
            }
        }

        // The backups hold this computer's sign-in values: that folder stays on this computer and is never uploaded.
        static string Backup(string ourFolder, Dictionary<string, byte[]> had, IEnumerable<string> names)
        {
            DateTime time = DateTime.Now;
            Func<string> at = () => Path.Combine(ourFolder, "backup", time.ToString("yyyyMMdd-HHmmss-fff"));
            while (Directory.Exists(at())) time = time.AddMilliseconds(1);      // the clock can repeat itself
            string folder = at(), list = Path.Combine(folder, "new.txt");
            foreach (string name in names.Where(n => had[n] != null)) Write(At(folder, name), had[name]);
            // written last: a backup without this list was cut short and is never used
            Write(list, Encoding.UTF8.GetBytes(string.Join("\n", names.Where(n => had[n] == null).ToArray())));
            return list;
        }

        // Backups hold sign-in values, so only the newest 3 stay. Only folders named like ours are ever removed.
        static void Prune(string ourFolder)
        {
            int kept = 0;
            try
            {
                foreach (string old in Directory.GetDirectories(Path.Combine(ourFolder, "backup"))
                    .Where(d => Regex.IsMatch(Path.GetFileName(d), @"^[0-9]{8}-[0-9]{6}-[0-9]{3}\z"))
                    .OrderByDescending(d => d, StringComparer.Ordinal))
                {
                    if (kept < 3 && File.Exists(Path.Combine(old, "new.txt"))) { kept++; continue; }
                    Writing(Path.GetFullPath(old));
                    Directory.Delete(old, true);
                }
            }
            catch (Exception) { }                                    // the settings are in: it goes next time
        }

        // Three values decide: last applied, on the laptop now, on the PC now.
        sealed class Merge
        {
            public Dictionary<string, string> Last = new Dictionary<string, string>();   // unit to hash
            public IDictionary<string, bool> Answers;
            public readonly PrefsResult Result = new PrefsResult();

            public bool Take(string unit, string laptop, string pc)
            {
                string mine = laptop == null ? null : Hash(laptop), theirs = pc == null ? null : Hash(pc), last;
                if (mine == theirs) { Last[unit] = theirs; return false; }
                bool known = Last.TryGetValue(unit, out last), take = true;
                if (!(Result.FirstRun || (known ? mine == last : mine == null)))
                {
                    if (known && theirs == last) return false;       // only the laptop changed
                    if (unit == "file:" + Effects) take = false;     // changed on both: the laptop's, no question
                    else if (!Answers.TryGetValue(unit, out take))
                    {
                        Result.Questions.Add(new PrefsQuestion { Unit = unit });
                        return false;
                    }
                }
                Last[unit] = theirs;
                if (take) Result.Changed++;
                return take;
            }
        }

        // Only the values taken are rewritten; every other byte of the laptop's file stays as rekordbox wrote it.
        static void Keys(string file, string text, string prefix, Dictionary<string, string> pc, Merge merge,
            Dictionary<string, byte[]> output)
        {
            var laptop = Values(text, null);
            bool changed = false;
            if (!text.Contains("</PROPERTIES>"))
                text = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\r\n\r\n<PROPERTIES>\r\n</PROPERTIES>\r\n";
            foreach (var setting in pc)
            {
                string mine;
                laptop.TryGetValue(setting.Key, out mine);
                if (!merge.Take(prefix + setting.Key, mine, setting.Value)) continue;
                var old = new Regex("<VALUE\\s+name=\"" + Regex.Escape(setting.Key) + "\"\\s+val=\"[^\"]*\"\\s*/>");
                if (setting.Value == null)                          // Undo: it was not there before
                    text = Regex.Replace(text, "[ \\t]*" + old + "\\r?\\n?", "");
                else
                {
                    string line = "<VALUE name=\"" + setting.Key + "\" " + new XAttribute("val", setting.Value) + "/>";
                    text = old.IsMatch(text) ? old.Replace(text, m => line)
                        : text.Insert(text.LastIndexOf("</PROPERTIES>"), "  " + line + "\r\n");
                }
                changed = true;
            }
            if (changed) output[file] = new UTF8Encoding(false).GetBytes(text);
        }

        // shared both ways, so reading never stops rekordbox from saving at that moment
        static byte[] Read(string path)
        {
            if (!File.Exists(path)) return null;
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                var bytes = new MemoryStream();
                file.CopyTo(bytes);
                return bytes.ToArray();
            }
        }

        static bool Same(byte[] a, byte[] b) { return a == null ? b == null : b != null && a.SequenceEqual(b); }

        // a settings file cut short or full of zeros is never read as if it were whole, nor written over
        static byte[] Load(string folder, string name)
        {
            byte[] bytes = Read(At(folder, name));
            if (bytes != null && !Whole(name, bytes))
                throw new InvalidDataException(name + " is damaged, so nothing was changed. Open rekordbox once, " +
                    "close it, then try again.");
            return bytes;
        }

        static bool Whole(string name, byte[] bytes)
        {
            string text = Text(bytes).TrimEnd();
            return name.EndsWith(".csv") ? text.StartsWith("@file")
                : text.EndsWith("</PROPERTIES>") || text.EndsWith("<PROPERTIES/>");
        }

        static Dictionary<string, string> Applied(string stateFile)
        {
            try
            {
                var applied = Json().Deserialize<Dictionary<string, string>>(File.ReadAllText(stateFile));
                if (applied != null) return applied;
            }
            catch (ArgumentException) { }                            // not JSON
            throw new InvalidDataException("The record of the last import is damaged, so nothing was changed: " + stateFile);
        }

        // every way in ends in a sentence for him: nothing is thrown at the thread that calls
        static PrefsResult Plainly(Func<PrefsResult> work)
        {
            try { return work(); }
            catch (Exception e) { return Stopped(Sentence(e)); }
        }

        static string Sentence(Exception e)
        {
            return e is InvalidDataException ? e.Message
                : "A file could not be read or written, so nothing was changed: " + e.Message;
        }

        static string Text(byte[] bytes)
        {
            return bytes == null ? "" : new StreamReader(new MemoryStream(bytes)).ReadToEnd();
        }

        static Dictionary<string, string> Values(string text, HashSet<string> only)
        {
            var values = new Dictionary<string, string>();
            foreach (Match m in Regex.Matches(text, "<VALUE\\s+name=\"([^\"]*)\"\\s+val=\"([^\"]*)\"\\s*/>"))
                if (only == null || only.Contains(m.Groups[1].Value))
                    values[m.Groups[1].Value] = WebUtility.HtmlDecode(m.Groups[2].Value);
            return values;
        }

        // the incoming file is from outside: anything not listed, now or once, refuses the whole of it
        static PrefsPack Unpack(string inFile)
        {
            try
            {
                if (new FileInfo(inFile).Length > Limit) return null;
                var p = Json().Deserialize<PrefsPack>(File.ReadAllText(inFile, Encoding.UTF8));
                foreach (string key in Retired) p.Settings.Remove(key);
                int slot;
                bool good = p.Skipped != null
                    && p.Settings.All(s => MainKeys.Contains(s.Key) && s.Value != null)
                    && p.Play.All(s => PlayKeys.Contains(s.Key) && s.Value != null)
                    && p.Files.All(f => (FileNames.Contains(f.Key) || Mapping.IsMatch(f.Key))
                        && (f.Key.EndsWith(".csv") ? Whole(f.Key, Convert.FromBase64String(f.Value))
                            : Xml(Convert.FromBase64String(f.Value)).Root.Name == "PROPERTIES"))
                    && p.Slots.All(s => s.Track.All(a => SlotFields.Contains(a.Key) && a.Value != null)
                        && int.TryParse(s.Track["idx"], out slot) && slot >= 0 && slot < 64 && slot.ToString() == s.Track["idx"]
                        && IsWav(Convert.FromBase64String(s.Wav)))
                    && p.Slots.Select(s => s.Track["idx"]).Distinct().Count() == p.Slots.Count;
                return good ? p : null;
            }
            catch (Exception) { return null; }                       // not readable is the same as not ours
        }

        static XDocument Xml(byte[] bytes)
        {
            using (var reader = XmlReader.Create(new MemoryStream(bytes))) return XDocument.Load(reader);   // no DTD
        }

        static XDocument Sampler(byte[] bytes)
        {
            return bytes != null ? Xml(bytes) : new XDocument(new XElement("PROPERTIES"));
        }

        static XElement SamplerSet(XDocument doc, bool create)
        {
            XElement value = doc.Root.Elements("VALUE").FirstOrDefault(v => (string)v.Attribute("name") == "SamplerSet");
            if (value == null && create) doc.Root.Add(value = new XElement("VALUE", new XAttribute("name", "SamplerSet")));
            if (value == null) return null;
            if (value.Element("SamplerSet") == null && create) value.Add(new XElement("SamplerSet"));
            return value.Element("SamplerSet");
        }

        static Dictionary<string, string> Fields(XElement track)
        {
            return SlotFields.Where(f => track.Attribute(f) != null).ToDictionary(f => f, f => track.Attribute(f).Value);
        }

        static byte[] Sound(XElement track)
        {
            string url = (string)track.Attribute("url");
            return url == null ? null : Read(url);
        }

        static string SlotValue(Dictionary<string, string> fields, byte[] sound)
        {
            string value;
            return string.Join("\n", SlotFields.Select(f => fields.TryGetValue(f, out value) ? value : "").ToArray())
                + "\n" + (sound == null ? "" : Hash(sound));
        }

        static bool IsWav(byte[] b)
        {
            return b.Length > 12 && Encoding.ASCII.GetString(b, 0, 4) == "RIFF" && Encoding.ASCII.GetString(b, 8, 4) == "WAVE";
        }

        static int Version(string settings)                          // 70300 is 7.3.0; 0 when unknown
        {
            string text;
            int version;
            return Values(settings, null).TryGetValue("LaunchedVersion", out text)
                && int.TryParse(text, out version) ? version : 0;
        }

        static string Hash(string text) { return Hash(Encoding.UTF8.GetBytes(text)); }

        static string Hash(byte[] bytes)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
        }

        static string At(string folder, string name) { return Path.Combine(folder, name.Replace('/', '\\')); }

        static JavaScriptSerializer Json() { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }; }

        static PrefsResult Stopped(string why) { return new PrefsResult { Stop = why }; }

        static void Place(string path, byte[] bytes)                 // null: no file there
        {
            if (bytes != null) Write(path, bytes);
            else if (File.Exists(path))
            {
                Writing(Path.GetFullPath(path));
                File.Delete(path);
            }
        }

        // Music.Write swaps a finished temporary file in, so a crash never leaves half a file.
        static void Write(string path, byte[] bytes)
        {
            path = Path.GetFullPath(path);
            Writing(path + ".new");
            Writing(path);
            Music.Write(path, bytes);
        }
    }
}
