"""Windows .NET Framework build tasks for xt.yaml. No shell or package restore."""
import argparse
import os
from pathlib import Path
import re
import subprocess
import unicodedata


ROOT = Path(__file__).resolve().parent
REFERENCES = (
    "mscorlib", "System", "System.Core", "System.Web.Extensions",
    "System.Windows.Forms", "System.Drawing", "WPF/UIAutomationClient",
    "WPF/UIAutomationTypes", "WPF/WindowsBase",
)


def compiler():
    sdks = subprocess.check_output(["dotnet", "--list-sdks"], text=True)
    for line in reversed(sdks.splitlines()):
        match = re.fullmatch(r"(\d+)\.(\S+) \[(.+)\]", line)
        if match and int(match[1]) >= 8:
            return Path(match[3]) / line.split()[0] / "Roslyn/bincore/csc.dll"
    raise SystemExit("Install .NET SDK 8 or newer.")


def lint(files):
    for path in files:
        text = path.read_text(encoding="utf-8-sig")
        if re.search(r"(?m)[ \t]+$|\t|^(<<<<<<<|>>>>>>>|=======)", text) or not unicodedata.is_normalized("NFC", text):
            raise SystemExit(f"Invalid whitespace, normalization or conflict in {path}")
    print(f"Checked {len(files)} source files.")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("task", choices=["All", "Build", "Test", "Check", "Lint", "UI", "Run"])
    task = parser.parse_args().task
    os.chdir(ROOT)
    sources, tests = [sorted((ROOT / folder).rglob("*.cs"), key=lambda p: p.name.lower())
                      for folder in ("src", "tests")]
    if not sources or not tests:
        raise SystemExit("Missing application or test sources")
    # Lint needs no compiler, so the Linux framework job can run it too.
    if task == "Lint":
        lint(sources + tests)
        return
    runtime = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319"
    if not runtime.is_dir():
        raise SystemExit("Requires Windows x64 with .NET Framework 4.8.")
    flags = ["dotnet", compiler(), "/noconfig", "/nostdlib+", "/langversion:latest",
             "/utf8output", "/nologo", "/deterministic+", "/optimize+", "/warn:4",
             "/warnaserror+", "/codepage:65001", f"/pathmap:{ROOT}=/_"]
    flags.extend(f"/reference:{runtime / ref}.dll" for ref in REFERENCES)
    Path("dist").mkdir(exist_ok=True)
    if task == "All":
        lint(sources + tests)
    if task in ("All", "Check"):
        subprocess.run([*flags, "/target:library", "/out:dist/check.dll", *sources], check=True)
    if task in ("All", "Build", "Run"):
        subprocess.run([*flags, "/target:winexe", "/main:XTyping.Program",
                        "/out:dist/X-Typing.exe", "/win32manifest:app.manifest", *sources], check=True)
    if task in ("All", "Test", "UI"):
        # CreateProcess does not find a relative path written with forward slashes.
        binary = str(ROOT / "dist" / ("UITest.exe" if task == "UI" else "Tests.exe"))
        subprocess.run([*flags, "/target:exe", "/debug:full", "/main:XTyping.Tests",
                        f"/out:{binary}", *sources, *tests], check=True)
        subprocess.run([binary, task], check=True)
    if task == "Run":
        subprocess.run([str(ROOT / "dist" / "X-Typing.exe")], check=True)


if __name__ == "__main__":
    main()
