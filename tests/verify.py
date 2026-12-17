"""Verify the PC release and replay ASL events with LiveSplit on Windows."""
import argparse
import hashlib
import os
import shutil
import struct
import subprocess
import tempfile
import xml.etree.ElementTree as ET
from pathlib import Path

PROJECT = Path(__file__).resolve().parents[1]
CSC = Path(os.environ["SystemRoot"]) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"

# Known hashes map to one of two layouts. The runtime checks the PE markers,
# so a verified patch that preserves the memory layout needs no extra state.
BUILDS = {
    "d16a43d5110f569f1c2b01daba7b0921e146a375d97525ae03c8c08f562fc947": "original",
    "309c536b77349c05765403181e35c6d1b28a0a9bd4a63700a9de39ce46b03f78": "original",
    "47d703aed077a9b8c00a67d24928d853cd2a04354c8ee68ad0c52910572001c2": "original",
    "f6d0bedf227fa587bd52565d4736b882b987df870b3c075d58d8627fac31c856": "original",
    "e8805d4fbb57817c6f020e9368e079344eae70d9c0323878696f123d7b4f88b7": "fix2",
    "5028fad260a11eb1bb2f2fc98748f034d62c0b6ec5035bf6bceab4e367623d4b": "fix2",
}

# RVAs of the displacement fields in the game's script loader, clock and
# statistics code. Derive the watched data addresses independently of ASL.
REFERENCES = {
    "original": (0x8D5C1, 0x8D5F6, 0x9D6C6, 0x9D64E, 0x9D6AE, 0x9D6A3,
                 0x9D6CC, 0xBE7E4, 0x9D5E2, 0x11E408),
    "fix2": (0x50EC87, 0x50ECC4, 0x41BA7E, 0x5301CE, 0x530287, 0x530274,
             0x530299, 0x57D7D9, 0x53010E, 0x65F175),
}


def build_fixture(path, directory):
    exe = path.read_bytes()
    build = BUILDS.get(hashlib.sha256(exe).hexdigest())
    if build is None:
        raise ValueError("Unknown executable SHA-256. No tested memory layout for this file.")
    pe = struct.unpack_from("<I", exe, 0x3C)[0]
    assert exe[pe:pe + 6] == b"PE\0\0\x64\x86"
    section_count = struct.unpack_from("<H", exe, pe + 6)[0]
    sections = pe + 24 + struct.unpack_from("<H", exe, pe + 20)[0]
    for i in range(section_count):
        name, _, rva, size, offset = struct.unpack_from("<8sIIII", exe, sections + i * 40)
        if name.rstrip(b"\0") == b".text":
            break
    else:
        raise ValueError("Missing .text section")

    def displacement(at):
        assert rva <= at <= rva + size - 4
        return struct.unpack_from("<i", exe, offset + at - rva)[0]

    def relative(at):
        return at + 4 + displacement(at)

    fields = ("mainSize", "scriptSpace", "clockMs", "attempts", "passed", "last",
              "passTime", "attacksWon", "jumps", "rampages")
    addresses = dict(zip(fields, map(relative, REFERENCES[build]), strict=True))
    addresses["build"] = pe + 8
    addresses["imageSize"] = pe + 0x50
    addresses["opcode"] = addresses.pop("scriptSpace") + 0x3CAE3
    addresses["name3"] = addresses["opcode"] + 3
    addresses["name5"] = addresses["opcode"] + 5
    addresses["balloons"] = (relative(0x660A8D) + displacement(0x660AC5)
                             if build == "fix2" else displacement(0x11E4F0))
    (directory / "header.bin").write_bytes(exe[:0x200])
    (directory / "addresses.txt").write_text(
        "\n".join(f"{key} {value}" for key, value in addresses.items()), encoding="ascii")
    return build

# Mission table indices in speedrun order, independent of the ASL route array.
ORDER = [
    7, 44, 45, 46, 50, 51, 47, 55, 52, 53, 56, 48, 54, 49, 57, 58, 61, 59, 62, 66,
    67, 68, 69, 60, 70, 63, 71, 72, 64, 65, 84, 85, 73, 74, 78, 86, 75, 79, 80,
    93, 94, 87, 81, 88, 89, 82, 76, 96, 97, 95, 77, 90, 91, 98, 83, 11, 92, 99, 100,
]


def load_missions(game):
    raw = (game / "Data/main.scm").read_bytes()
    assert hashlib.sha256(raw).hexdigest() == "2c0b42dd2b9069ac5d781a4eb2d4af5a6bb542237f538c3ff7f3dbc8a4697369"
    scm = raw[8:]
    offsets = (*struct.unpack_from("<101I", scm, 0x7678), len(scm))
    assert offsets[0] == 0x3CAE3
    event = struct.pack("<IB", 0x2FB30, 10)
    assert scm.count(event) == len(set(ORDER)) == 59
    attack = scm[offsets[10]:offsets[11]]
    assert attack.startswith(b"8\x02\nBUILD\0") and b"\x0a\x05" in attack[attack.index(b"EM_PASS\0"):][:30]
    for i in ORDER:
        block = scm[offsets[i]:offsets[i+1]]
        key = block.split(event)[1][:7].decode("ascii")
        opcode = int.from_bytes(block[:2], "little")
        pos = 5 if opcode == 0x1EA else 3
        name = block[pos:].split(b"\0")[0].decode("ascii")
        yield f"{key} {opcode} {name}"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--game", type=Path, required=True)
    parser.add_argument("--livesplit", type=Path, required=True)
    parser.add_argument("--exe", type=Path, action="append",
                        help="Executable or backup to inspect. Repeat for multiple builds.")
    args = parser.parse_args()
    ls = args.livesplit.resolve()
    events = list(load_missions(args.game))
    assert len({line.split()[0] for line in events}) == 59
    for name, count in (("NMG 62", 62), ("Story 59", 59)):
        run = ET.parse(PROJECT / f"GTA VCS PC - {name}.lss")
        assert len(run.findall("Segments/Segment")) == count
        assert not run.findtext("LayoutPath")
        assert run.findtext("AttemptCount") == "0" and not run.findall(".//Attempt")
        assert not run.findall(".//RealTime") and not run.findall(".//GameTime")
    for name in ("GTA VCS PC.lsl", "GTA VCS PC - NMG AutoSkip.lsl"):
        layout = ET.parse(PROJECT / name)
        assert [x.text for x in layout.findall(".//ScriptPath")] == ["LiveSplit.GTAVCSPC.asl"]
    with tempfile.TemporaryDirectory(prefix="vcs-replay-") as directory:
        tmp = Path(directory)
        (tmp / "events.txt").write_text("\n".join(events), encoding="ascii")
        # The ASL compiler resolves its metadata references against the test cwd.
        for dll in ("LiveSplit.Core.dll", "System.Memory.dll", "System.Text.Json.dll"):
            if (ls / dll).is_file():
                shutil.copyfile(ls / dll, tmp / dll)
        shutil.copyfile(ls / "LiveSplit.exe.config", tmp / "Replay.exe.config")
        shutil.copyfile(ls / "x64/livesplit_core.dll", tmp / "livesplit_core.dll")
        subprocess.run([
            CSC, "/nologo", "/platform:x64", "/out:Replay.exe", "/r:LiveSplit.Core.dll",
            "/r:" + str(ls / "Components/LiveSplit.ScriptableAutoSplit.dll"),
            PROJECT / "tests/Replay.cs",
        ], cwd=tmp, check=True)
        for path in args.exe or [args.game / "gta_vcs.exe"]:
            build = build_fixture(path, tmp)
            subprocess.run([tmp / "Replay.exe", ls, PROJECT, build], cwd=tmp, check=True)


if __name__ == "__main__":
    main()
