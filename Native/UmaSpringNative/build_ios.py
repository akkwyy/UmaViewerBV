"""Build the arm64 iOS CySpring static library."""
import argparse
import os
from pathlib import Path
import subprocess


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sdk", default=os.environ.get("IPHONEOS_SDK"))
    parser.add_argument("--clang", default=os.environ.get("CXX", "clang++"))
    parser.add_argument("--ar", default=os.environ.get("AR", "llvm-ar"))
    parser.add_argument("--target", default="arm64-apple-ios15.0")
    parser.add_argument("--output", type=Path)
    args = parser.parse_args()

    if not args.sdk:
        parser.error("Pass --sdk or set IPHONEOS_SDK to an iPhoneOS SDK directory.")

    root = Path(__file__).resolve().parents[2]
    source = Path(__file__).resolve().parent / "src/kernel.cpp"
    build_dir = Path(__file__).resolve().parent / "build/ios-arm64"
    obj = build_dir / "kernel.o"
    output = args.output or root / "Assets/Plugins/iOS/libUmaSpringNative.a"
    build_dir.mkdir(parents=True, exist_ok=True)
    output.parent.mkdir(parents=True, exist_ok=True)

    compile_command = [
        args.clang,
        f"--target={args.target}",
        "-isysroot",
        args.sdk,
        "-stdlib=libc++",
        "-std=c++17",
        "-O3",
        "-fPIC",
        "-fvisibility=hidden",
        "-fno-exceptions",
        "-fno-rtti",
        "-fno-fast-math",
        "-ffp-contract=off",
        "-fno-strict-aliasing",
        "-fno-math-errno",
        "-c",
        str(source),
        "-o",
        str(obj),
    ]
    subprocess.run(compile_command, check=True)

    if output.exists():
        output.unlink()
    subprocess.run([args.ar, "rcs", str(output), str(obj)], check=True)

    header = output.read_bytes()[:8]
    if header != b"!<arch>\n":
        raise RuntimeError("Expected a static archive at " + str(output))
    print("Built iOS ARM64 CySpring: " + str(output))


if __name__ == "__main__":
    main()