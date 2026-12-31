import os
import shutil
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
# 使用 .NET Framework 32 位目录下的编译器，指定 /platform:x86 保证生成 32 位进程
CS_COMPILER = r"C:\Windows\Microsoft.NET\Framework\v4.0.30319\c" + "sc.exe"

exe_out = os.path.join(HERE, "ServerAppHost.exe")
cmd = [
    CS_COMPILER,
    "/nologo",
    "/target:exe",
    "/platform:x86",
    "/optimize+",
    "/out:" + exe_out,
    os.path.join(HERE, "Program.cs"),
    os.path.join(HERE, "NativeBridge.cs"),
    os.path.join(HERE, "GsmBridge.cs"),
]
print("Running compiler...")
rc = subprocess.call(cmd, cwd=HERE)
if rc != 0:
    print("Build FAILED, rc =", rc)
    sys.exit(rc)

cfg_out = exe_out + ".config"
with open(cfg_out, "w") as f:
    f.write('<?xml version="1.0"?>\n<configuration>\n'
            '  <startup useLegacyV2RuntimeActivationPolicy="true">\n'
            '    <supportedRuntime version="v4.0"/>\n'
            '  </startup>\n</configuration>\n')

target_dir = r"D:\Works\reverse_cf\CFServerFull\cf_hostsrv"
for src in (exe_out, cfg_out):
    dst = os.path.join(target_dir, os.path.basename(src))
    shutil.copy2(src, dst)
    print("Copied ->", dst)

print("Build OK:", exe_out)
