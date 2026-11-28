"""Download and unpack a portable .NET SDK into scripts/tools/dotnet (no admin needed).

The game's official modding setup requires .NET SDK 6+ (netstandard2.1).
This machine only has the .NET 8 *runtime*; this script vendors a private SDK
so we can build the mod without touching system installs.

Usage: python scripts/tools/fetch_dotnet_sdk.py [version]
"""
import sys
import urllib.request
import zipfile
from pathlib import Path

VERSION = sys.argv[1] if len(sys.argv) > 1 else "8.0.404"
URL = f"https://dotnetcli.azureedge.net/dotnet/Sdk/{VERSION}/dotnet-sdk-{VERSION}-win-x64.zip"
TOOLS = Path(__file__).resolve().parent
ZIP = TOOLS / f"dotnet-sdk-{VERSION}-win-x64.zip"
DEST = TOOLS / "dotnet"


def main() -> int:
    if (DEST / "dotnet.exe").exists():
        print(f"already present: {DEST / 'dotnet.exe'}")
        return 0
    if not ZIP.exists() or ZIP.stat().st_size < 100_000_000:
        print(f"downloading {URL}")
        with urllib.request.urlopen(URL, timeout=120) as resp, ZIP.open("wb") as fh:
            total = int(resp.headers.get("Content-Length") or 0)
            done = 0
            while True:
                chunk = resp.read(1 << 20)
                if not chunk:
                    break
                fh.write(chunk)
                done += len(chunk)
                if total and done % (32 << 20) < (1 << 20):
                    print(f"  {done / 1e6:.0f}/{total / 1e6:.0f} MB", flush=True)
    print(f"extracting -> {DEST}")
    DEST.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(ZIP) as zf:
        zf.extractall(DEST)
    print("done:", DEST / "dotnet.exe")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
