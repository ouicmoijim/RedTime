#!/bin/sh
# Installe RedTime pour l'utilisateur courant, sans droits administrateur.
# Pour Fedora, CachyOS et Arch, préférer le paquet : il se met à jour avec le système.
#   ./install.sh            installe ou met à jour
#   ./install.sh --remove   désinstalle, sans toucher aux données
set -eu

here=$(cd "$(dirname "$0")" && pwd)
data=${XDG_DATA_HOME:-$HOME/.local/share}
config=${XDG_CONFIG_HOME:-$HOME/.config}
program=$HOME/.local/lib/redtime
link=$HOME/.local/bin/redtime
id=io.github.ouicmoijim.RedTime
extension=redtime@ouicmoijim.github.io

if [ "$(id -u)" = 0 ]; then
    echo "Run this without sudo: RedTime installs for your own account." >&2
    exit 1
fi

# Demande à RedTime de s'arrêter : il enregistre d'abord ce qui est en cours.
stop() {
    for process in /proc/[0-9]*; do
        if [ "$(readlink "$process/exe" 2>/dev/null || true)" = "$program/redtime" ]; then
            kill -TERM "${process#/proc/}" 2>/dev/null || true
            tries=0
            while [ -d "$process" ] && [ $tries -lt 50 ]; do
                sleep 0.1
                tries=$((tries + 1))
            done
        fi
    done
}

remove_files() {
    rm -rf "$program" "$data/gnome-shell/extensions/$extension"
    rm -f "$link" "$data/applications/$id.desktop" "$data/metainfo/$id.metainfo.xml" "$data/icons/hicolor/scalable/apps/$id.svg"
    for size in 48 64 128 256; do
        rm -f "$data/icons/hicolor/${size}x${size}/apps/$id.png"
    done
}

refresh() {
    if command -v update-desktop-database >/dev/null 2>&1; then
        update-desktop-database "$data/applications" >/dev/null 2>&1 || true
    fi
    if command -v gtk-update-icon-cache >/dev/null 2>&1; then
        gtk-update-icon-cache -q -t "$data/icons/hicolor" >/dev/null 2>&1 || true
    fi
}

if [ "${1:-}" = "--remove" ]; then
    stop
    remove_files
    rm -f "$config/autostart/$id.desktop"
    refresh
    echo "RedTime is removed. Your data is still in $data/RedTime."
    exit 0
fi

stop
remove_files
mkdir -p "$program" "$data" "$HOME/.local/bin"
cp -R "$here/lib/redtime/." "$program/"
cp -R "$here/share/applications" "$here/share/icons" "$here/share/metainfo" "$here/share/gnome-shell" "$data/"
cp -R "$here/share/licenses/redtime" "$program/licenses"
ln -s "$program/redtime" "$link"

# Le menu du bureau ne cherche pas toujours dans ~/.local/bin.
sed -i "s|^Exec=.*|Exec=\"$program/redtime\"|" "$data/applications/$id.desktop"
refresh

echo "RedTime is installed. Open it from your apps menu."
case "${XDG_CURRENT_DESKTOP:-}" in
    *GNOME*) echo "On GNOME, log out and back in once, then turn on the RedTime extension from its window." ;;
esac
