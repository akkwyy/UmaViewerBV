"""Download and build the SQLite3 Multiple Ciphers arm64 iOS static library."""
import argparse
import hashlib
import os
from pathlib import Path
import subprocess
import urllib.request
import zipfile

VERSION = "2.7.1"
SQLITE_VERSION = "3.54.1"
ARCHIVE_NAME = f"sqlite3mc-{VERSION}-sqlite-{SQLITE_VERSION}-amalgamation.zip"
ARCHIVE_SHA256 = "d6bc59678e015c5ac6d3ec5d7b657c351230b36c8052b185e446c9d52ba01af0"
DEFAULT_URL = (
    "https://ghfast.top/https://github.com/utelle/SQLite3MultipleCiphers/"
    f"releases/download/v{VERSION}/{ARCHIVE_NAME}"
)


def sha256(path):
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def download(url, destination):
    if destination.exists() and sha256(destination) == ARCHIVE_SHA256:
        return
    destination.parent.mkdir(parents=True, exist_ok=True)
    print("Downloading " + url)
    urllib.request.urlretrieve(url, destination)
    actual = sha256(destination)
    if actual != ARCHIVE_SHA256:
        raise RuntimeError(f"SHA256 mismatch: expected {ARCHIVE_SHA256}, got {actual}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sdk", default=os.environ.get("IPHONEOS_SDK"))
    parser.add_argument("--clang", default=os.environ.get("CC", "clang"))
    parser.add_argument("--ar", default=os.environ.get("AR", "llvm-ar"))
    parser.add_argument("--target", default="arm64-apple-ios15.0")
    parser.add_argument("--url", default=DEFAULT_URL)
    parser.add_argument("--output", type=Path)
    args = parser.parse_args()

    if not args.sdk:
        parser.error("Pass --sdk or set IPHONEOS_SDK to an iPhoneOS SDK directory.")

    root = Path(__file__).resolve().parents[2]
    native_dir = Path(__file__).resolve().parent
    build_dir = native_dir / "build"
    archive = build_dir / ARCHIVE_NAME
    source_dir = build_dir / "src"
    obj = build_dir / "sqlite3mc.o"
    output = args.output or root / "Assets/Plugins/iOS/libsqlite3mc.a"

    download(args.url, archive)
    source_dir.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(archive) as bundle:
        bundle.extractall(source_dir)

    source = source_dir / "sqlite3mc_amalgamation.c"
    if not source.exists():
        raise RuntimeError("sqlite3mc_amalgamation.c missing from archive")

    compile_command = [
        args.clang,
        f"--target={args.target}",
        "-isysroot",
        args.sdk,
        "-std=c11",
        "-O3",
        "-fPIC",
        "-DSQLITE_THREADSAFE=1",
        "-DSQLITE_ENABLE_COLUMN_METADATA=1",
        "-DSQLITE_ENABLE_FTS5=1",
        "-DSQLITE_HAS_CODEC=1",
        f"-I{source_dir}",
        "-c",
        str(source),
        "-o",
        str(obj),
    ]
    subprocess.run(compile_command, check=True)

    output.parent.mkdir(parents=True, exist_ok=True)
    if output.exists():
        output.unlink()
    subprocess.run([args.ar, "rcs", str(output), str(obj)], check=True)

    header = output.read_bytes()[:8]
    if header != b"!<arch>\n":
        raise RuntimeError("Expected a static archive at " + str(output))
    print("Built iOS ARM64 SQLite3MC: " + str(output))


if __name__ == "__main__":
    main()