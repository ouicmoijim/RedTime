#!/usr/bin/env bash
# Essaie RedTime installé, sans bureau : l'agent démarre, reste léger, s'arrête proprement, et la fenêtre s'ouvre.
#   tests/linux/smoke.sh <dossier du programme> [capture.png]
set -euo pipefail
program=$1
shot=${2:-}
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
export HOME=$work/home XDG_RUNTIME_DIR=$work/run XDG_DATA_HOME=$work/data XDG_CONFIG_HOME=$work/config LANG=C.UTF-8
mkdir -p "$HOME" "$XDG_RUNTIME_DIR"
chmod 700 "$XDG_RUNTIME_DIR"
data=$work/redtime

fail() {
    echo "ÉCHEC : $1" >&2
    cat "$data"/logs/* 2>/dev/null >&2 || true
    exit 1
}

inside() {
    "$program/redtime" --background --data-dir "$data" &
    agent=$!
    sleep 15
    kill -0 "$agent" 2>/dev/null || fail "l'agent s'est arrêté"
    [ -f "$data/redtime.db" ] || fail "aucune base"

    memory=$(awk '/^Private_/ { sum += $2 } END { print sum }' "/proc/$agent/smaps_rollup")
    ticks=$(awk '{ print $14 + $15 }' "/proc/$agent/stat")
    echo "Agent : $memory Ko de mémoire privée, $((ticks * 1000 / $(getconf CLK_TCK))) ms de processeur en 15 s"
    [ "$memory" -lt 10240 ] || fail "l'agent dépasse 10 Mo"

    # Une seconde copie s'efface devant la première.
    timeout 20 "$program/redtime" --background --data-dir "$data" || fail "la seconde copie ne s'est pas arrêtée"

    if command -v xvfb-run >/dev/null; then
        xvfb-run -a -s "-screen 0 1280x800x24" bash -c '
            "$1/ui/redtime-ui" --data-dir "$2" & ui=$!
            sleep 8
            kill -0 $ui || exit 1
            [ -z "$3" ] || import -window root "$3" || true
            kill -TERM $ui; wait $ui || true' _ "$program" "$data" "$shot" || fail "la fenêtre ne reste pas ouverte"
        [ ! -s "$data/logs/fenetre.log" ] || fail "la fenêtre a noté une erreur"
    fi

    kill -TERM "$agent"
    wait "$agent" || fail "l'agent ne s'est pas arrêté proprement"
}

export -f inside fail
export program shot data
dbus-run-session -- bash -euo pipefail -c inside
echo "Réussi"
