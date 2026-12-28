#!/bin/bash
case ":${PATH:-}:" in *:/bin:*) ;; *) PATH="${PATH:+$PATH:}/usr/local/bin:/usr/bin:/bin";; esac
export PATH
pc_initial_mapping=${SDL_GAMECONTROLLERCONFIG:-}
[[ ${#pc_initial_mapping} -le 100000 ]] || unset SDL_GAMECONTROLLERCONFIG
unset pc_initial_mapping
export -n sdl_controllerconfig 2>/dev/null || true
export PM_SCRIPTNAME="${PM_SCRIPTNAME:-${0##*/}}"

pc_write_log() {
 local log_dir=$1 phase=$2 rc=$3 out_file=${4:-}
 local target="$log_dir/log.txt"
 local model os_name mem_line
 model=$(tr -d '\0\r\n' </proc/device-tree/model 2>/dev/null || true)
 os_name=$(grep -m1 '^PRETTY_NAME=' /etc/os-release /usr/lib/os-release 2>/dev/null | cut -d= -f2- | tr -d '"\r' || true)
 [[ -n $os_name ]] || os_name=$(grep -m1 '^NAME=' /etc/os-release /usr/lib/os-release 2>/dev/null | cut -d= -f2- | tr -d '"\r' || true)
 mem_line=$(awk '/^(MemTotal|MemAvailable|SwapTotal|SwapFree):/{printf "%s %s kB | ",$1,$2}' /proc/meminfo 2>/dev/null || true)
 {
  printf '=== PORTLANDIA LOG: %s ===\n' "${PM_SCRIPTNAME:-${0##*/}}"
  printf 'Fecha UTC: %s | Fase: %s | Salida: %s\n' "$(date -u +%Y-%m-%dT%H:%M:%SZ 2>/dev/null || true)" "$phase" "$rc"
  printf 'Script: %s\nCarpeta: %s\n' "$0" "$log_dir"
  printf 'Sistema: %s | Modelo: %s | OS: %s | CFW: %s\n' "$(uname -srm 2>/dev/null || true)" "${model:-desconocido}" "${os_name:-desconocido}" "${CFW_NAME:-${PORTLANDIA_FIRMWARE:-auto}}"
  printf 'Entorno: DISPLAY=%s WAYLAND=%s VIDEO=%s AUDIO=%s UID=%s\n' "${DISPLAY:-}" "${WAYLAND_DISPLAY:-}" "${SDL_VIDEODRIVER:-auto}" "${SDL_AUDIODRIVER:-auto}" "$(id -u 2>/dev/null || true)"
  [[ -z $mem_line ]] || printf 'Memoria: %s\n' "$mem_line"
  if [[ -n $out_file && -s $out_file ]]; then
   printf '\n--- Salida lanzador ---\n'
   tail -n 120 "$out_file" 2>/dev/null || cat "$out_file" 2>/dev/null || true
  fi
  if [[ -r $log_dir/logs/game.log && -s $log_dir/logs/game.log ]]; then
   printf '\n--- logs/game.log (ultimas 90 lineas) ---\n'
   tail -n 90 "$log_dir/logs/game.log" 2>/dev/null || true
  fi
 } > "$target" 2>/dev/null || true
}

script_dir=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd -P) || exit 2
script_real=$0
if command -v readlink >/dev/null 2>&1; then
 script_real=$(readlink -f "$0" 2>/dev/null || printf '%s' "$0")
fi
real_dir=$(CDPATH= cd -- "$(dirname -- "$script_real")" && pwd -P 2>/dev/null || printf '%s' "$script_dir")
parent_dir=$(CDPATH= cd -- "$script_dir/.." && pwd -P 2>/dev/null || true)
grand_dir=$(CDPATH= cd -- "$script_dir/../.." && pwd -P 2>/dev/null || true)
pm_dir=
if [[ -n ${directory:-} ]]; then pm_dir="/${directory#/}"; fi
ports=$script_dir
root=
for base in \
 "$script_dir" "$real_dir" \
 "$pm_dir" "${HM_PORTS_DIR:-}" "${PORTS_DIR:-}" "${GAMEDIR:-}" "${TEMP_DATA_DIR:-}" "${EMU_DIR:-}" "${SDCARD_PATH:-}" "${ROM_DIR:-}" \
 "$parent_dir" "$grand_dir" \
 /roms/ports /roms2/ports /opt/roms/ports \
 /userdata/roms/ports /storage/roms/ports /storage/roms2/ports \
 /mnt/union/ports /mnt/sdcard/ports /mnt/mmc/ports /mnt/usb/ports \
 /mnt/union/ROMS/Ports /mnt/sdcard/ROMS/Ports /mnt/mmc/ROMS/Ports /mnt/usb/ROMS/Ports \
 /mnt/mmc/Roms/PORTS /mnt/sdcard/Roms/PORTS /mnt/mmc/Roms/Ports /mnt/sdcard/Roms/Ports \
 /mnt/SDCARD/Data/ports /mnt/SDCARD/Roms/PORTS /mnt/SDCARD/Roms/Ports /mnt/SDCARD/Ports \
 "/mnt/SDCARD/Roms/PORTS (PORTS)" "/mnt/SDCARD/Roms/Ports (PORTS)" \
 "${HOME:-/tmp}/retrodeck/roms/portmaster" "${HOME:-/tmp}/Ports" "${HOME:-/tmp}/ports"; do
 [[ -n $base ]] || continue
 for candidate in \
  "$base/mummydemastered" "$base/.ports/mummydemastered" \
  "$base/ports/mummydemastered" "$base/ports/.ports/mummydemastered" \
  "$base/Ports/mummydemastered" "$base/PORTS/mummydemastered" \
  "$base/Roms/PORTS/mummydemastered" "$base/Roms/Ports/mummydemastered" \
  "$base/ROMS/Ports/mummydemastered" "$base/ROMS/PORTS/mummydemastered" \
  "$base/Data/ports/mummydemastered" "$base/roms/ports/mummydemastered" "$base/roms/portmaster/mummydemastered"; do
  if [[ -r "$candidate/run-console.sh" ]]; then root=$(CDPATH= cd -- "$candidate" && pwd -P); break 2; fi
 done
 if [[ ${base##*/} == "mummydemastered" ]] && [[ -r "$base/run-console.sh" ]]; then root=$(CDPATH= cd -- "$base" && pwd -P); break; fi
done

if [[ -z $root ]]; then
 msg='Falta la carpeta mummydemastered junto al lanzador.'
 printf '%s\n' "$msg" >&2
 _pc_miss=$(mktemp /tmp/portlandia-miss.XXXXXX 2>/dev/null || printf '/tmp/portlandia-miss-%s' "$$")
 printf '%s\n' "$msg" >"$_pc_miss" 2>/dev/null || true
 pc_write_log "$ports" CARPETA_FALTANTE 4 "$_pc_miss"
 rm -f -- "$_pc_miss" 2>/dev/null || true
 exit 4
fi

_pc_out=$(mktemp /tmp/portlandia-out.XXXXXX 2>/dev/null || printf '/tmp/portlandia-out-%s' "$$")
rm -f -- "$root/log.txt" 2>/dev/null || true
rc=0
bash "$root/run-console.sh" "$@" >"$_pc_out" 2>&1 || rc=$?
if [[ -t 1 && -s $_pc_out ]]; then cat "$_pc_out"; fi
if (( rc != 0 )); then
 pc_write_log "$root" LANZADOR "$rc" "$_pc_out"
fi
rm -f -- "$_pc_out" 2>/dev/null || true
exit "$rc"
