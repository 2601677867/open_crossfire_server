"""Compile cf_loginsrv.exe (Debug) with Roslyn csc + rsp file.
References = dependency DLLs already present in cf_loginsrv/bin/Debug."""
import os
import subprocess
import sys
import xml.etree.ElementTree as ET

ROOT = os.path.dirname(os.path.abspath(__file__))
DOTNET = r"C:\Program Files\dotnet\dotnet.exe"
ROSLYN_CSC = r"C:\Program Files\dotnet\sdk\10.0.302\Roslyn\bincore\csc.dll"
BINDIR = os.path.join(ROOT, "cf_loginsrv", "bin", "Debug")

csproj = os.path.join(ROOT, "cf_loginsrv", "cf_loginsrv.csproj")
tree = ET.parse(csproj)
srcs = []
for el in tree.getroot().iter():
    if el.tag.split("}")[-1] == "Compile":
        inc = el.get("Include")
        if inc:
            for part in inc.split(";"):
                p = os.path.join(ROOT, "cf_loginsrv", part.replace("\\", "/"))
                if os.path.isfile(p):
                    srcs.append(p)
srcs.sort()

FW = r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
refs = ["mscorlib", "System", "System.Core", "System.Data", "System.Xml",
        "System.Xml.Linq", "System.Data.DataSetExtensions",
        "System.Management", "System.ServiceProcess",
        "Microsoft.CSharp", "Microsoft.VisualBasic"]
refargs = ["/reference:" + os.path.join(FW, r + ".dll") for r in refs]
for dll in ["Commons.dll", "Network.dll", "DBGWManager.dll", "Security.dll"]:
    p = os.path.join(BINDIR, dll)
    if not os.path.isfile(p):
        print("missing dependency:", p)
        sys.exit(1)
    refargs.append("/reference:" + p)

out = os.path.join(BINDIR, "cf_loginsrv.exe")
rsp_lines = [
    "/nologo",
    "/target:exe",
    "/platform:anycpu32bitpreferred",
    "/define:DEBUG;TRACE;USE_CFVIP_SYSTEM",
    "/langversion:8",
    "/unsafe+",
    "/nowarn:0618,0169,0649,0219,0414",
    "/nostdlib+",
    "/out:" + out,
] + refargs + ['"' + s + '"' for s in srcs]

rsp = os.path.join(BINDIR, "_build.rsp")
with open(rsp, "w", encoding="utf-8") as fp:
    fp.write("\n".join(rsp_lines))

print("Compiling cf_loginsrv (%d sources)..." % len(srcs))
rc = subprocess.call([DOTNET, "exec", ROSLYN_CSC, "@" + rsp])
if rc != 0:
    print("Build FAILED, rc =", rc)
    sys.exit(rc)
print("Build OK:", out)
