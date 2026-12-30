#!/usr/bin/env bash
# Démarre un vrai bureau sans écran, y ouvre deux terminaux l'un après l'autre, puis vérifie dans la base que RedTime
# a vu chacun passer au premier plan.
#   tests/linux/desktop.sh <sway|plasma|gnome> <dossier de l'archive>
set -euo pipefail
desktop=$1
archive=$2
work=$(mktemp -d)
export HOME=$work/home XDG_RUNTIME_DIR=$work/run LANG=C.UTF-8
export XDG_SESSION_TYPE=wayland LIBGL_ALWAYS_SOFTWARE=1
export data=$work/redtime agent=$archive/lib/redtime/redtime
mkdir -p "$HOME/.local/share" "$XDG_RUNTIME_DIR" "$HOME/bin"
chmod 700 "$XDG_RUNTIME_DIR"

# Deux programmes différents, tirés du même terminal.
cp "$(command -v foot)" "$HOME/bin/premier"
cp "$(command -v foot)" "$HOME/bin/second"

cat > "$work/scene.sh" <<'SCENE'
#!/usr/bin/env bash
"$agent" --background --data-dir "$data" & redtime=$!
sleep 4
"$HOME/bin/premier" --app-id=premier sleep 60 & premier=$!
sleep 6
"$HOME/bin/second" --app-id=second sleep 60 & second=$!
sleep 6
kill $second; sleep 4
kill $premier; sleep 2
kill -TERM $redtime; wait $redtime
touch "$HOME/fini"
SCENE
chmod +x "$work/scene.sh"
export scene=$work/scene.sh

case $desktop in
    sway)
        export XDG_CURRENT_DESKTOP=sway WLR_BACKENDS=headless WLR_LIBINPUT_NO_DEVICES=1 WLR_RENDERER=pixman
        echo "exec $scene" > "$work/sway.conf"
        dbus-run-session -- sway -c "$work/sway.conf" > "$work/bureau.log" 2>&1 &
        ;;
    plasma)
        export XDG_CURRENT_DESKTOP=KDE
        dbus-run-session -- kwin_wayland --virtual --width 1280 --height 720 --no-lockscreen --exit-with-session "$scene" > "$work/bureau.log" 2>&1 &
        ;;
    gnome)
        export XDG_CURRENT_DESKTOP=GNOME
        cp -R "$archive/share/gnome-shell" "$HOME/.local/share/"
        cat > "$work/gnome.sh" <<'GNOME'
#!/usr/bin/env bash
gsettings set org.gnome.shell enabled-extensions "['redtime@ouicmoijim.github.io']"
gsettings set org.gnome.shell welcome-dialog-last-shown-version 9999
gnome-shell --wayland --headless --virtual-monitor 1280x720 & shell=$!
for _ in $(seq 60); do
    [ -S "$XDG_RUNTIME_DIR/wayland-0" ] && break
    sleep 0.5
done
sleep 5
WAYLAND_DISPLAY=wayland-0 "$scene"
kill $shell
GNOME
        dbus-run-session -- bash "$work/gnome.sh" > "$work/bureau.log" 2>&1 &
        ;;
    *)
        echo "Bureau inconnu : $desktop" >&2
        exit 2
        ;;
esac
compositor=$!

for _ in $(seq 90); do
    if [ -e "$HOME/fini" ]; then
        break
    fi
    sleep 1
done
kill "$compositor" 2>/dev/null || true

seen=$(sqlite3 "$data/redtime.db" "
    SELECT a.name || ' ' || SUM(p.end_utc - p.start_utc)
    FROM active_spans p JOIN sessions s ON s.id = p.session_id JOIN apps a ON a.id = s.app_id
    GROUP BY a.id" 2>/dev/null || true)
echo "Au premier plan, en secondes :"
echo "$seen"
if [ "$(echo "$seen" | grep -ciE '^(premier|second) ')" != 2 ]; then
    echo "ÉCHEC : les deux fenêtres n'ont pas été vues." >&2
    tail -n 60 "$work/bureau.log" >&2 || true
    cat "$data"/logs/* >&2 2>/dev/null || true
    exit 1
fi
rm -rf "$work"
echo "Réussi"
