"""Verify desktop artifacts only. Nothing is uploaded."""
from pathlib import Path
import hashlib
import zipfile
root = Path(__file__).resolve().parent.parent
setup = root / "Diskbound-Setup.exe"
source = root / "Redistribution" / "Diskbound-third-party-sources.zip"

def digest(stream):
    return hashlib.file_digest(stream, "sha256").hexdigest().upper()

if __name__ == "__main__":
    with zipfile.ZipFile(source) as archive:
        members = set(archive.namelist()) - {"SHA256SUMS"}
        if len(members) != len(archive.infolist()) - 1:
            raise ValueError("Duplicate entries")
        for line in archive.read("SHA256SUMS").decode().splitlines():
            name = line[66:]
            members.remove(name)
            with archive.open(name) as fp:
                if digest(fp) != line[:64]:
                    raise ValueError(name)
        if members:
            raise ValueError("Incomplete inventory")
    rows = []
    for path in (setup, source):
        with path.open("rb") as fp:
            rows.append(digest(fp) + "  " + path.name + "\n")
    (root / "SHA256SUMS.txt").write_bytes("".join(rows).encode("ascii"))
