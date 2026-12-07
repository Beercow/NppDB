"""Build the Windows x64 release with Mono, MinGW-w64 and the SQLite NuGet archive."""
import argparse
import hashlib
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import xml.etree.ElementTree as ET
import zipfile

parser = argparse.ArgumentParser()
parser.add_argument("sqlite_nupkg", type=Path)
parser.add_argument("output", type=Path)
args = parser.parse_args()
root = Path(__file__).resolve().parents[1]
out = args.output.resolve() / "NppDB"
managed = out / "managed"
(managed / "x64").mkdir(parents=True, exist_ok=True)
if hashlib.sha256(args.sqlite_nupkg.read_bytes()).hexdigest() != "f5f86b80729323890da590a8c7ba7957f04e2735e583d075220d1521745e9f4c":
    raise ValueError("Expected Stub.System.Data.SQLite.Core.NetFramework 1.0.119")
with zipfile.ZipFile(args.sqlite_nupkg) as archive:
    for source, target in [("lib/net46/System.Data.SQLite.dll", managed / "System.Data.SQLite.dll"),
                           ("build/net46/x64/SQLite.Interop.dll", managed / "x64/SQLite.Interop.dll")]:
        target.write_bytes(archive.read(source))

def mono_tool(name):
    if os.getenv("MONO_TOOLS"):
        return ["mono", str(Path(os.environ["MONO_TOOLS"]) / (name + ".exe"))]
    return [name]

projects = [root / name for name in ("NppDB.Comm", "NppDB.Core", "NppDB.Plugin")]
projects += [root / "modern/providers" / name for name in ("MSSQL", "SQLite", "AccessPostgres")]
ns = {"m": "http://schemas.microsoft.com/developer/msbuild/2003"}
for folder in projects:
    project = ET.parse(next(folder.glob("*.csproj")))
    assembly = project.findtext(".//m:AssemblyName", namespaces=ns)
    namespace = project.findtext(".//m:RootNamespace", namespaces=ns)
    command = mono_tool("mcs") + ["-target:library", "-optimize+", "-platform:anycpu",
                                    "-out:" + str(managed / (assembly + ".dll"))]
    for ref in ["System.Data", "System.Xml", "System.Xml.Linq", "System.Drawing", "System.Windows.Forms",
                "System.Core", "System.DirectoryServices", "Microsoft.CSharp", "System.Data.DataSetExtensions"]:
        command.append("-r:" + ref)
    for ref in ["NppDB.Comm", "NppDB.Core", "System.Data.SQLite"]:
        if ref == "NppDB.Comm" and assembly == ref: continue
        if ref == "NppDB.Core" and assembly != "NppDB.Plugin": continue
        if ref == "System.Data.SQLite" and assembly != "NppDB.SQLite": continue
        command.append("-r:" + str(managed / (ref + ".dll")))
    with tempfile.TemporaryDirectory() as tmp:
        for item in project.findall(".//m:EmbeddedResource", ns):
            path = Path(item.get("Include").replace("\\", "/"))
            if path.suffix != ".resx":
                name = item.findtext("m:LogicalName", namespaces=ns)
                command.append("-resource:" + str(folder/path) + "," + name)
                continue
            name = namespace + "." + ".".join(path.with_suffix(".resources").parts)
            dest = Path(tmp) / name
            subprocess.run(mono_tool("resgen") + ["/useSourcePath", str(folder/path), str(dest)], check=True)
            command.append("-resource:" + str(dest) + "," + name)
        for item in project.findall(".//m:Compile", ns):
            command.append(str(folder / item.get("Include").replace("\\", "/")))
        subprocess.run(command, check=True)
cc = os.getenv("CC") or shutil.which("x86_64-w64-mingw32-gcc") or "x86_64-w64-mingw32-gcc-posix"
subprocess.run([cc, "-shared", "-Os", "-s", "-o", str(out / "NppDB.dll"), str(root/"modern/host.c")], check=True)
