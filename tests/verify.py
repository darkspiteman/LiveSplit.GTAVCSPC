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

# Mission table indices in speedrun order, independent of the ASL route array.
ORDER = [
    7, 44, 45, 46, 50, 51, 47, 55, 52, 53, 56, 48, 54, 49, 57, 58, 61, 59, 62, 66,
    67, 68, 69, 60, 70, 63, 71, 72, 64, 65, 84, 85, 73, 74, 78, 86, 75, 79, 80,
    93, 94, 87, 81, 88, 89, 82, 76, 96, 97, 95, 77, 90, 91, 98, 83, 11, 92, 99, 100,
]


def load_missions(game):
    exe = (game / "gta_vcs.exe").read_bytes()
    assert hashlib.sha256(exe).hexdigest() == "d16a43d5110f569f1c2b01daba7b0921e146a375d97525ae03c8c08f562fc947"
    raw = (game / "Data/main.scm").read_bytes()
    assert hashlib.sha256(raw).hexdigest() == "2c0b42dd2b9069ac5d781a4eb2d4af5a6bb542237f538c3ff7f3dbc8a4697369"
    scm = raw[8:]
    offsets = (*struct.unpack_from("<101I", scm, 0x7678), len(scm))
    assert offsets[0] == 0x3CAE3 and 0xDEC790 + offsets[0] == 0xE29273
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
        subprocess.run([tmp / "Replay.exe", ls, PROJECT], cwd=tmp, check=True)


if __name__ == "__main__":
    main()
