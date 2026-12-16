#!/bin/sh
set -eu
# Rebuild from supplied sources and generated Windows import libraries/icon resource.
# Requires clang and lld-link. No downloads or external runtime libraries.
# Output a fresh directory to avoid overwrites.
out=$(mktemp -d ./native_build_XXXXXXXX)
for spec in RadRecord RxRecord Axisore_Organise; do
 case "$spec" in RxRecord) flag=-DRX;; Axisore_Organise) flag=-DSETUP;; *) flag=;; esac
 clang -target i686-pc-windows-msvc -c -Oz -ffreestanding -fno-stack-protector $flag runner.c -o "$out/$spec.obj"
 lld-link /entry:entry /subsystem:windows,6.01 /nodefaultlib /machine:x86 /dynamicbase /nxcompat /out:"$out/$spec.exe" "$out/$spec.obj" k2u.lib u2u.lib icon.res
done
printf '%s\n' "$out"
