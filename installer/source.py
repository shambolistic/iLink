"""Only include public source inputs. Never collect working builds or diagnostics."""
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED
inputs = [Path(n) for n in ("README.md", "NOTICES.md", "LICENSE", "build.ps1", "unpack.py")]
for folder in ("src","tests","installer","installer/checks","docs"):
    inputs.extend(p for p in Path(folder).glob("*") if p.is_file() and p.suffix in {
        ".cs",".csproj",".manifest",".ico",".ps1",".py",".iss",".md",".png"})
with ZipFile("release/iLink-source.zip", "w", ZIP_DEFLATED) as z:
    for p in sorted(inputs):
        z.write(p, "iLink/"+p.as_posix())
