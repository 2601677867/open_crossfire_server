"""Compile cf_gamesrv.exe (Debug, AnyCPU->x86 host) with the Framework/Roslyn csc,
mirroring build_hostsrv.py. Sources = csproj <Compile> items (glob-based)."""
import glob
import os
import subprocess
import sys

ROOT = os.path.dirname(os.path.abspath(__file__))
DOTNET = r"C:\Program Files\dotnet\dotnet.exe"
ROSLYN_CSC = r"C:\Program Files\dotnet\sdk\10.0.302\Roslyn\bincore\csc.dll"

# Parse <Compile Include> items straight from the csproj (authoritative list).
import xml.etree.ElementTree as ET
import re as _re

csproj = os.path.join(ROOT, "cf_gamesrv", "cf_gamesrv.csproj")
ns = {"msb": "http://schemas.microsoft.com/developer/msbuild/2003"}
tree = ET.parse(csproj)
srcs = []
for el in tree.getroot().iter():
    tag = el.tag.split("}")[-1]
    if tag == "Compile":
        inc = el.get("Include")
        if inc:
            for part in inc.split(";"):
                p = os.path.join(ROOT, "cf_gamesrv", part.replace("\\", "/"))
                if os.path.isfile(p):
                    srcs.append(p)
srcs.sort()
print("csproj Compile items resolved:", len(srcs))

out = os.path.join(ROOT, "cf_gamesrv", "bin", "Debug", "cf_gamesrv.exe")
FW = r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
FWREF = r"C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.7.2"
refdir = FWREF if os.path.isdir(FWREF) else FW

refs = ["mscorlib", "System", "System.Core", "System.Data", "System.Xml",
        "System.Xml.Linq", "System.Management", "System.ServiceProcess",
        "System.Net.Http", "Microsoft.CSharp", "Microsoft.VisualBasic"]
refargs = []
for r in refs:
    p1 = os.path.join(refdir, r + ".dll")
    p2 = os.path.join(FW, r + ".dll")
    refargs.append('"/reference:' + (p1 if os.path.isfile(p1) else p2) + '"')

rsp_lines = [
    "/nologo",
    "/target:exe",
    "/platform:anycpu32bitpreferred",
    "/define:DEBUG;TRACE;USE_CFVIP_SYSTEM;USE_CS_CHANNELLIST",
    "/langversion:8",
    "/unsafe+",
    "/nowarn:0618,0169,0649,0219,0414",
    "/nostdlib+",
    "/out:" + out,
] + refargs + ['"' + s + '"' for s in srcs]

rsp = os.path.join(ROOT, "cf_gamesrv", "bin", "Debug", "_build.rsp")
with open(rsp, "w", encoding="utf-8") as fp:
    fp.write("\n".join(rsp_lines))

print("Compiling cf_gamesrv (%d sources)..." % len(srcs))
rc = subprocess.call([DOTNET, "exec", ROSLYN_CSC, "@" + rsp])
if rc != 0:
    print("Build FAILED, rc =", rc)
    sys.exit(rc)
print("Build OK:", out)
