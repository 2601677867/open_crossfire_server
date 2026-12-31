"""Compile cf_hostsrv.exe (Debug, x86) with the Framework csc, referencing the existing Commons.dll."""
import glob
import os
import subprocess
import sys

ROOT = os.path.dirname(os.path.abspath(__file__))
DOTNET = r"C:\Program Files\dotnet\dotnet.exe"
ROSLYN_CSC = r"C:\Program Files\dotnet\sdk\10.0.302\Roslyn\bincore\csc.dll"

srcs = []
for pat in ["cf_hostsrv/*.cs", "cf_hostsrv/Config/*.cs", "cf_hostsrv/Log/*.cs",
            "cf_hostsrv/Manager/*.cs", "cf_hostsrv/Net/*.cs", "cf_hostsrv/Net/Udp/*.cs",
            "cf_hostsrv/Net/Udp/GameProto/*.cs", "cf_hostsrv/Properties/*.cs"]:
    srcs += sorted(glob.glob(os.path.join(ROOT, pat)))

out = os.path.join(ROOT, "cf_hostsrv", "bin", "Debug", "cf_hostsrv.exe")
commons = os.path.join(ROOT, "cf_hostsrv", "bin", "Debug", "Commons.dll")

FW = r"C:\Windows\Microsoft.NET\Framework\v4.0.30319"

cmd = [
    DOTNET, "exec", ROSLYN_CSC,
    "/nologo",
    "/target:exe",
    "/platform:x86",
    "/define:DEBUG;TRACE",
    "/langversion:8",
    "/nostdlib+",
    "/out:" + out,
    "/reference:" + FW + "\\mscorlib.dll",
    "/reference:" + FW + "\\System.dll",
    "/reference:" + FW + "\\System.Core.dll",
    "/reference:" + FW + "\\System.ServiceProcess.dll",
    "/reference:" + FW + "\\System.Xml.dll",
    "/reference:" + commons,
] + srcs

print("Compiling cf_hostsrv (%d sources)..." % len(srcs))
rc = subprocess.call(cmd)
if rc != 0:
    print("Build FAILED, rc =", rc)
    sys.exit(rc)
print("Build OK:", out)
