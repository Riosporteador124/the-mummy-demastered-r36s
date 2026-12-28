#!/bin/bash
# This host is ARMhf, even on a 64-bit frontend. Keep firmware discovery and
# remove only incompatible explicit library paths inherited from the frontend.
mummy_check_graphics() {
    local key file header
    for key in SDL_VIDEO_EGL_DRIVER SDL_VIDEO_GL_DRIVER ANDROID_SHIM_LIBEGL; do
        file=${!key:-}
        [[ $file == /* ]] || continue
        if [[ ! -r $file ]]; then unset "$key"; continue; fi
        command -v od >/dev/null 2>&1 || continue
        header=$(od -An -tx1 -N20 "$file" 2>/dev/null | tr -d '[:space:]') || continue
        if [[ $header == 7f454c46* && ( $header != 7f454c460101* || ${header:36:4} != 2800 ) ]]; then
            printf '[mummy] Se descarta una ruta gráfica incompatible con ARMhf (%s)\n' "$key"
            unset "$key"
        fi
    done
}
mummy_check_graphics
unset -f mummy_check_graphics

# Only matched RK3326 KMS profiles may use the private ARMhf userspace.
# Explicit paths in /tmp keep aliases off FAT/exFAT and out of the firmware.
mummy_gpu_dir=
mummy_gpu_aliases=(libMali.so libmali.so libEGL.so libEGL.so.1 libGLESv1_CM.so libGLESv1_CM.so.1 libGLESv2.so libGLESv2.so.2 libGLESv3.so libgbm.so libgbm.so.1)

mummy_release_graphics() {
    local alias
    if [[ ${mummy_gpu_dir:-} == /tmp/mummy-graphics.* && -d $mummy_gpu_dir ]]; then
        for alias in "${mummy_gpu_aliases[@]}"; do
            rm -f -- "$mummy_gpu_dir/$alias" || true
        done
        rmdir -- "$mummy_gpu_dir" 2>/dev/null || true
    fi
    mummy_gpu_dir=
}

mummy_hash_ok() {
    local digest
    [[ -s $1 && -r $1 ]] || return 1
    if command -v sha256sum >/dev/null 2>&1; then
        digest=$(sha256sum <"$1") || return 1
    else
        digest=$(busybox sha256sum <"$1" 2>/dev/null) || return 1
    fi
    [[ ${digest%% *} == "$2" ]]
}

mummy_kbase() {
    # KBASE_IOCTL_VERSION_CHECK, using the driver's own 11.7 request on a fresh fd.
    python3 -I -S -B - 2>/dev/null <<'PY'
import fcntl, os, struct
fd = os.open('/dev/mali0', os.O_RDWR | os.O_CLOEXEC)
try:
    reply = fcntl.ioctl(fd, 0xc0048000, struct.pack('=HH', 11, 7))
    print('%d.%d' % struct.unpack('=HH', reply))
finally:
    os.close(fd)
PY
}

mummy_darkosre_117() {
    local kernel=74fc69c7cf63fd54062cb8cba0c0e1f2ce90a62a8591fe97d34b51066d305b71
    local build='v1.r13p0-01rel0.8747d14aec16ec21ac2b2da252c4ec5f' file version
    [[ $(uname -r) == 4.4.189 ]] || return 1
    # dArkOS RE #62 contains kbase r12p0 (UK 11.7). The arm64 Mali library
    # identifies the userspace build only. Never load it into the ARMhf host.
    if mummy_hash_ok /boot/Image "$kernel"; then
        printf '%s\n' '[mummy] dArkOS RE kernel #62 verified, Mali kbase=11.7'
        return 0
    fi
    # Some images do not mount BOOT in the launcher namespace.
    version=$(mummy_kbase) || version=
    if [[ -z $version && $(uname -v) == '#62 SMP Sat Dec 13 08:49:45 CST 2025'* ]]; then
        version=11.7
    fi
    [[ $version == 11.7 ]] || return 1
    for file in /usr/lib/aarch64-linux-gnu/libMali.so /usr/lib/aarch64-linux-gnu/libmali-bifrost-g31-rxp0-gbm.so /usr/lib64/libMali.so /usr/lib/libMali.so; do
        [[ -r $file ]] || continue
        if LC_ALL=C grep -aFq -- "$build" "$file"; then
            printf '%s\n' '[mummy] dArkOS RE Mali kbase=11.7, G31 r13p0 verified'
            return 0
        fi
    done
    return 1
}

mummy_arkos_117() {
    local fw=${CFW_NAME:-} version kernel=f98abef15a14ec8cd68d438e2a42db61cf848b5b4aa14d550aa44bec32eda208
    [[ ${MUMMY_GRAPHICS:-auto} != firmware &&
       -z ${DISPLAY:-} && -z ${WAYLAND_DISPLAY:-} && $(uname -r) == 4.4.* &&
       -c /dev/mali0 && -r /proc/device-tree/compatible ]] || return 1
    case ${SDL_VIDEODRIVER:-auto} in auto|[Kk][Mm][Ss][Dd][Rr][Mm]) ;; *) return 1 ;; esac
    grep -aqF 'rockchip,rk3326' /proc/device-tree/compatible || return 1
    case ${PORTLANDIA_FIRMWARE:-} in
        dArkOSRE) mummy_darkosre_117; return $? ;;
        ArkOS) ;;
        *) return 1 ;;
    esac
    case ${fw,,} in
        arkos4clone|arkosclone) ;;
        ''|arkos) mummy_hash_ok /boot/Image "$kernel" || return 1 ;;
        *) return 1 ;;
    esac
    version=$(mummy_kbase) || version=
    printf '[mummy] Mali kbase=%s firmware=%s\n' "${version:-unknown}" "$fw"
    if [[ -n $version ]]; then
        [[ $version == 11.7 ]]
    elif [[ -r /boot/Image ]]; then
        mummy_hash_ok /boot/Image "$kernel"
    else
        [[ ${fw,,} == arkos4clone && ${CFW_VERSION:-} == 20261008 ]]
    fi
}

mummy_use_arkos_graphics() {
    local profile="$root/compat/rk3326-armhf" loader="$root/compat/portlibs/ld-linux-armhf.so.3"
    local driver="$profile/libMali.so" path alias obj label=arkos-rk3326-gbm-11.7
    mummy_arkos_117 || return 1
    if [[ ${PORTLANDIA_FIRMWARE:-} == dArkOSRE ]]; then label=darkosre-rk3326-g31-r13p0; fi
    if ! mummy_hash_ok "$driver" c02265ed3168d0be1313bc61f9e6832bf148a5e49bf4090d01e1626bfb17632c ||
       ! mummy_hash_ok "$profile/libdrm.so.2" a7da1dda85e6396fbcae9d8dad913118d5303a7970fa1eec7078ac33b0325beb ||
       ! mummy_hash_ok "$profile/libstdc++.so.6" d645196f285c921ad51fb34ab60f83e62c8f7189a3e9505f087395d6de8996e3; then
        printf '%s\n' '[mummy] Perfil ARMhf incompleto o dañado. Se usará el del firmware.' >&2
        return 1
    fi
    [[ -x $loader ]] || chmod u+x "$loader" 2>/dev/null || return 1
    mummy_gpu_dir=$(mktemp -d /tmp/mummy-graphics.XXXXXXXX) || return 1
    for alias in "${mummy_gpu_aliases[@]}"; do
        ln -s -- "$driver" "$mummy_gpu_dir/$alias" || { mummy_release_graphics; return 1; }
    done
    path="$mummy_gpu_dir:$profile:$root/compat/portlibs:$root/lib${arm_libs:+:$arm_libs}"
    for obj in "$root/ua_host" "$root/lib/libBlack_pc.so" "$root/compat/portlibs/libSDL2-2.0.so.0" "$driver"; do
        portlibs_probe "$loader" "$path" "$obj" || {
            printf '[mummy] ARMhf loader check failed for %s\n' "$obj" >&2
            mummy_release_graphics
            return 1
        }
    done
    launch_cmd=("$loader" --library-path "$path" "$root/ua_host")
    export SDL_VIDEO_EGL_DRIVER="$driver" SDL_VIDEO_GL_DRIVER="$driver" ANDROID_SHIM_LIBEGL="$driver"
    printf 'PORTLANDIA_GRAPHICS=%s abi=armhf SDL=private EGL=%s\n' "$label" "$driver"
}
