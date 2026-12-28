#!/bin/bash
set -eu

root=$(CDPATH= cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd -P) || exit 2
cd "$root" || exit 2
ulimit -c 0
mkdir -p "$root/logs" "$root/saves"
source "$root/compat/portcompat.sh"
_mummy_root=$root
portcompat_detect
portcompat_load_control Y
root=$_mummy_root
portcompat_controls
portcompat_apply_backends

mkdir -p "$root/reports"
chmod u+x "$root/ua_host" 2>/dev/null || true
if [[ ! -s $root/mummy.apk || ! -s $root/.mummy-r3.json || ! -s $root/android_package.json ||
      ! -s $root/main.1.com.portlandia.mummydemastered.obb || -e $root/.source-cleanup.pending.json ||
      $(cat "$root/.mummy-r3.json" 2>/dev/null) != "R3-43-$(stat -c %s "$root/mummy.apk" 2>/dev/null)" ]]; then
    if [[ $(uname -m) != aarch64 ]]; then
        echo "La preparación en consola requiere AArch64. Usa Preparar en Windows.cmd." >&2
        exit 4
    fi
    (
        exec 8>"/tmp/portlandia-mummy-$(id -u).lock"
        flock -n 8 || exit 125
        bash "$root/tools/setup.sh" "$root"
    ) || { rc=$?; tail -n 12 "$root/reports/setup.log" >&2 || true; exit "$rc"; }
fi

if [[ ! -r $root/mummy.apk || ! -r $root/main.1.com.portlandia.mummydemastered.obb ||
      ! -x $root/ua_host || ! -r $root/lib/libBlack_pc.so || ! -r $root/lib/libunity.so ||
      ! -r $root/lib/libmono.so || ! -r $root/lib/libmain.so ]]; then
    printf '%s\n' 'Faltan datos preparados. Consulta VERSION REQUERIDA.txt.' | tee "$root/logs/startup.log" >&2
    exit 4
fi
if [[ ! -x /lib/ld-linux-armhf.so.3 && ! -r $root/compat/portlibs/ld-linux-armhf.so.3 ]]; then
    printf '%s\n' 'Este sistema necesita un cargador Linux ARM de 32 bits o compat/portlibs.' | tee "$root/logs/startup.log" >&2
    exit 4
fi

mode=${1:-}
if [[ $mode != --handoff-child ]] && command -v systemd-run >/dev/null && command -v sudo >/dev/null &&
   systemd-run --help 2>/dev/null | grep -q -- '--wait' &&
   { [[ $mode == --handoff ]] || grep -q '/emulationstation.service' /proc/self/cgroup; } &&
   [[ -r /proc/device-tree/compatible ]] && grep -azq 'rockchip,rk3326' /proc/device-tree/compatible; then
    service=(sudo -n systemd-run --quiet --collect --wait --unit=portlandia-mummy
             --uid="$(id -u)" --gid="$(id -g)" --working-directory="$root")
    for variable in CFW_NAME CFW_VERSION SDL_GAMECONTROLLERCONFIG SDL_GAMECONTROLLERCONFIG_FILE SDL_AUDIODRIVER SDL_VIDEODRIVER XDG_RUNTIME_DIR DISPLAY WAYLAND_DISPLAY MUMMY_LANGUAGE MUMMY_GRAPHICS MUMMY_GPU_FLOOR MUMMY_CPU_GOV ANDROID_SLES_OUTPUT; do
        [[ ! -v $variable ]] || service+=(--setenv="$variable=${!variable}")
    done
    exec "${service[@]}" /bin/bash "$root/run-console.sh" --handoff-child
fi

exec 9>"/tmp/portlandia-mummy-$(id -u).lock"
flock -n 9 || exit 0

tmp_log="/tmp/portlandia-mummy-game-$(id -u).log"
exec >"$tmp_log" 2>&1
portcompat_report

restore_frontend=0
gpu=/sys/class/devfreq/ff400000.gpu
gpu_restore=
dmc=/sys/class/devfreq/dmc
dmc_restore_min=
cpu_gov=/sys/devices/system/cpu/cpu0/cpufreq/scaling_governor
cpu_restore=
cpu_max=/sys/devices/system/cpu/cpu0/cpufreq/scaling_max_freq
cpu_max_restore=
cleanup() {
    if declare -F mummy_release_graphics >/dev/null; then mummy_release_graphics; fi
    if [[ -n $cpu_restore ]]; then
        printf '%s\n' "$cpu_restore" | sudo -n tee "$cpu_gov" >/dev/null 2>&1 || true
    fi
    if [[ -n $cpu_max_restore ]]; then
        printf '%s\n' "$cpu_max_restore" | sudo -n tee "$cpu_max" >/dev/null 2>&1 || true
    fi
    if [[ -n $gpu_restore ]]; then
        printf '%s\n' "$gpu_restore" | sudo -n tee "$gpu/min_freq" >/dev/null 2>&1 || true
    fi
    if [[ -n $dmc_restore_min ]]; then
        printf '%s\n' "$dmc_restore_min" | sudo -n tee "$dmc/min_freq" >/dev/null 2>&1 || true
    fi
    if [[ -s $tmp_log ]]; then
        cp -f "$tmp_log" "$root/logs/game.log" 2>/dev/null || true
    fi
    rm -f "$tmp_log" 2>/dev/null || true
    if [[ $restore_frontend == 1 ]]; then
        sudo -n systemctl start emulationstation.service || true
    fi
}
trap cleanup EXIT
trap 'exit 143' TERM INT
if [[ $mode == --handoff-child ]]; then
    if systemctl is-active --quiet emulationstation.service; then
        sudo -n systemctl stop emulationstation.service
        restore_frontend=1
    fi
    [[ -n ${DISPLAY:-} || -n ${WAYLAND_DISPLAY:-} ]] || export SDL_VIDEODRIVER=kmsdrm
fi

if [[ -r /proc/device-tree/compatible ]] && grep -azq 'rockchip,rk3326' /proc/device-tree/compatible; then
    if [[ ${MUMMY_GPU_FLOOR:-1} == 1 && -r $gpu/min_freq && -r $gpu/max_freq && -r $gpu/available_frequencies ]]; then
        want_gpu=400000000
        if grep -qw 520000000 "$gpu/available_frequencies"; then
            want_gpu=520000000
        elif grep -qw 480000000 "$gpu/available_frequencies"; then
            want_gpu=480000000
        fi
        read -r gpu_min <"$gpu/min_freq"
        read -r gpu_max <"$gpu/max_freq"
        if [[ $gpu_min =~ ^[0-9]+$ && $gpu_max =~ ^[0-9]+$ ]] && (( gpu_min < want_gpu && gpu_max >= want_gpu )); then
            if printf '%s\n' "$want_gpu" | sudo -n tee "$gpu/min_freq" >/dev/null 2>&1; then
                gpu_restore=$gpu_min
                printf '[mummy] GPU floor %d MHz for this session\n' "$(( want_gpu / 1000000 ))"
            fi
        fi
    fi
    if [[ -r $dmc/min_freq && -r $dmc/max_freq ]]; then
        read -r dmc_min <"$dmc/min_freq"
        read -r dmc_max <"$dmc/max_freq"
        if [[ $dmc_min =~ ^[0-9]+$ && $dmc_max =~ ^[0-9]+$ ]] && (( dmc_min < dmc_max )); then
            if printf '%s\n' "$dmc_max" | sudo -n tee "$dmc/min_freq" >/dev/null 2>&1; then
                dmc_restore_min=$dmc_min
                printf '[mummy] DDR floor %d MHz for this session\n' "$(( dmc_max / 1000000 ))"
            fi
        fi
    fi
    if [[ ${MUMMY_CPU_GOV:-performance} != off && -r $cpu_gov ]]; then
        read -r orig_gov <"$cpu_gov" || orig_gov=
        if [[ -n $orig_gov && $orig_gov != "${MUMMY_CPU_GOV:-performance}" ]]; then
            if printf '%s\n' "${MUMMY_CPU_GOV:-performance}" | sudo -n tee "$cpu_gov" >/dev/null 2>&1; then
                cpu_restore=$orig_gov
                printf '%s\n' "[mummy] CPU governor ${MUMMY_CPU_GOV:-performance} for this session"
            fi
        fi
    fi
    if [[ -r $cpu_max && -r /sys/devices/system/cpu/cpu0/cpufreq/scaling_available_frequencies ]]; then
        read -r orig_cmax <"$cpu_max" || orig_cmax=
        if grep -qw 1296000 /sys/devices/system/cpu/cpu0/cpufreq/scaling_available_frequencies && [[ $orig_cmax =~ ^[0-9]+$ ]] && (( orig_cmax < 1296000 )); then
            if printf '%s\n' 1296000 | sudo -n tee "$cpu_max" >/dev/null 2>&1; then
                cpu_max_restore=$orig_cmax
                printf '%s\n' '[mummy] CPU max 1296 MHz for this session'
            fi
        fi
    fi
fi

arm_libs=$(portcompat_arm32_libdirs)
source "$root/compat/native-graphics.sh"
export LD_LIBRARY_PATH="$root/lib${arm_libs:+:$arm_libs}${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}"
export MUMMY_SAVE_DIR="$root/saves"
export UA_DISPLAY=sdl UA_FPS=1 UA_FRAME_RATE=desktop UA_SDK_INT=23
export UA_SWAP_INTERVAL="${UA_SWAP_INTERVAL:-0}"
export UA_THREAD_PRIORITY=1
export UA_GL_MEMO="${UA_GL_MEMO:-0}"
export UA_GL_DSCLEAR=0
export UA_GL_SAMECLEAR=0
export UA_AFFINITY="${UA_AFFINITY:-UnityMain:3 SDLAudioP2:1 *:0-2}"
export UA_PAD_LAYOUT=nintendo SDL_GAMECONTROLLER_USE_BUTTON_LABELS=0
export ANDROID_SLES_OUTPUT="${ANDROID_SLES_OUTPUT:-auto}"
export ANDROID_SLES_APLAY_DEVICES="${ANDROID_SLES_APLAY_DEVICES:-default plughw:0,0}"
export MUMMY_LANGUAGE="${MUMMY_LANGUAGE:-es}"
if [[ -z ${SDL_GAMECONTROLLERCONFIG_FILE:-} && -r /opt/inttools/gamecontrollerdb.txt ]]; then
    export SDL_GAMECONTROLLERCONFIG_FILE=/opt/inttools/gamecontrollerdb.txt
fi
if [[ -z ${DISPLAY:-} && -z ${WAYLAND_DISPLAY:-} ]]; then
    export SDL_VIDEODRIVER="${SDL_VIDEODRIVER:-kmsdrm}"
fi

source "$root/compat/portlibs.sh"
if ! mummy_use_arkos_graphics; then
    printf '%s\n' 'PORTLANDIA_GRAPHICS=firmware abi=armhf'
    if ! portlibs_select "$root" "$root/ua_host" "$LD_LIBRARY_PATH"; then
        printf '%s\n' '[mummy] No se han podido resolver las bibliotecas ARMhf.' >&2
        exit 4
    fi
    launch_cmd=("${PORTLIBS_RUN[@]}")
fi

portcompat_before_exec "$root/ua_host" || true
rc=0
"${launch_cmd[@]}" "$root" || rc=$?
exit "$rc"
