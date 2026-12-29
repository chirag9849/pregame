"""A kit's songs (made by LibraryTest kit) as one rekordbox XML file, which rekordbox imports itself:
Preferences > Advanced > Database > rekordbox xml. Titles, keys, beat grids, hot cues on their pads, playlists; no waveforms.

    python rekordbox_xml.py <kit folder> <list> <song folder on the other computer> <out.xml> [<kit whose cues fill in>]

list: size, MD5, place below the song folder, name in the kit; tabs between. A song without hot cues in the kit gets those of the last kit.

It reads the file back and compares every beat and every cue with the kit."""
import gzip, json, os, struct, sys
import xml.etree.ElementTree as X
from urllib.parse import quote, unquote


def beats(path):
    """(beat in the bar, tempo, second) of each beat, from rekordbox's own analysis file."""
    d = open(path, "rb").read()
    at = d.index(b"PQTZ")
    head, n = struct.unpack(">I", d[at + 4:at + 8])[0], struct.unpack(">I", d[at + 20:at + 24])[0]
    return [(b, t / 100, ms / 1000) for b, t, ms in struct.iter_unpack(">HHI", d[at + head:at + head + 8 * n])]


def grid(all_beats):
    """The beats at which a new tempo has to be told: where it changes, or where counting on from the last one is over 5 ms off."""
    told = []
    for i, (bar, tempo, at) in enumerate(all_beats):
        if not told or tempo != told[-1][2] or abs(told[-1][3] + (i - told[-1][0]) * 60 / tempo - at) > 0.005:
            told.append((i, bar, tempo, at))
    return told


def pad(kind):
    """rekordbox's library numbers the pads A B C 1 2 3 and D to H 5 to 9; the XML has 0 to 7, and -1 for a memory cue."""
    return kind - 1 if kind < 4 else kind - 2


def read(kit):
    raw = open(os.path.join(kit, "test.songs"), "rb").read()
    return [json.loads(x) for x in (gzip.decompress(raw) if raw[:2] == b"\x1f\x8b" else raw).decode("utf-8").splitlines()]


def main(kit, places, songs_at, out, cues_from=None):
    head, *lines = read(kit)
    place = {x.split("\t")[3]: songs_at.strip("/") + "/" + x.split("\t")[2] for x in open(places, encoding="utf-8").read().splitlines()}
    more = {s["To"]: s["Rows"]["djmdCue"] for s in read(cues_from)[1:]} if cues_from else {}
    root = X.Element("DJ_PLAYLISTS", Version="1.0.0")
    X.SubElement(root, "PRODUCT", Name="rekordbox", Version="7.3.0", Company="AlphaTheta")
    collection = X.SubElement(root, "COLLECTION", Entries=str(len(lines)))
    number, wanted = {}, {}
    for i, song in enumerate(lines, 1):
        c, names = song["Rows"]["djmdContent"][0], song["Names"]
        name = lambda column: (names.get(column) or {}).get("Name") or ""
        rows = song["Rows"]["djmdCue"] or more.get(song["To"], [])
        number[song["To"]] = str(i)
        t = X.SubElement(collection, "TRACK", TrackID=str(i), Name=c["Title"] or "", Artist=name("ArtistID"), Album=name("AlbumID"), Genre=name("GenreID"),
                         Kind=song["To"].rsplit(".")[-1].upper() + " File", Size=str(c["FileSize"]), TotalTime=str(c["Length"]), AverageBpm="%.2f" % (c["BPM"] / 100),
                         Tonality=(names.get("KeyID") or {}).get("ScaleName") or "", Comments=c["Commnt"] or "", Rating="0",
                         Location="file://localhost/" + quote(place[song["To"]], safe="/:"))
        found = beats(os.path.join(kit, "carried", *c["AnalysisDataPath"].strip("/").split("/")))
        for _, bar, tempo, at in grid(found):
            X.SubElement(t, "TEMPO", Inizio="%.3f" % at, Bpm="%.2f" % tempo, Metro="4/4", Battito=str(bar))
        cues = sorted((pad(q["Kind"]), q["InMsec"]) for q in rows)
        for p, ms in cues:
            X.SubElement(t, "POSITION_MARK", Name="", Type="0", Start="%.3f" % (ms / 1000), Num=str(p))
        assert all(q["OutMsec"] in (-1, None) for q in rows), song["To"] + " has a loop, which is not written yet"
        wanted[place[song["To"]]] = found, cues
    top = X.SubElement(X.SubElement(root, "PLAYLISTS"), "NODE", Type="0", Name="ROOT")
    for p in head["Playlists"]:
        if not p["Songs"]:
            continue
        assert len(p["Path"]) == 1, "a playlist in a folder is not written yet"
        node = X.SubElement(top, "NODE", Name=p["Path"][0], Type="1", KeyType="0", Entries=str(len(p["Songs"])))
        for s in p["Songs"]:
            X.SubElement(node, "TRACK", Key=number[s])
    top.set("Count", str(len(top)))
    X.indent(root)
    X.ElementTree(root).write(out, encoding="UTF-8", xml_declaration=True)

    # Read back.
    root, worst, marks, changes = X.parse(out).getroot(), 0, 0, 0
    for t in root.iter("TRACK"):
        if "Location" not in t.attrib:
            continue
        found, cues = wanted.pop(unquote(t.get("Location")[len("file://localhost/"):]))
        told = [(float(x.get("Inizio")), float(x.get("Bpm")), int(x.get("Battito"))) for x in t.iter("TEMPO")]
        changes += len(told) > 1
        k = count = 0
        for bar, tempo, at in found:
            if k + 1 < len(told) and at >= told[k + 1][0]:
                k, count = k + 1, 0
            worst = max(worst, abs(told[k][0] + count * 60 / told[k][1] - at))
            assert (told[k][2] - 1 + count) % 4 + 1 == bar, t.get("Location")
            count += 1
        assert cues == [(int(m.get("Num")), round(float(m.get("Start")) * 1000)) for m in t.iter("POSITION_MARK")], t.get("Location")
        marks += len(cues)
    assert not wanted and worst < 0.006
    print(len(lines), "songs,", marks, "hot cues,", changes, "songs with more than one tempo entry, no beat more than %.1f ms off" % (worst * 1000))
    print("playlists:", ", ".join(n.get("Name") + " " + n.get("Entries") for n in root.iter("NODE") if n.get("Type") == "1"))


if __name__ == "__main__":
    main(*sys.argv[1:])
