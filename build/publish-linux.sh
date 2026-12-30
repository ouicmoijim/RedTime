#!/usr/bin/env bash
# Fabrique l'archive de RedTime pour Linux dans artifacts/linux, et y prépare les fichiers des paquets Fedora et Arch.
# À lancer sur Linux, avec le SDK .NET 10, clang et les fichiers de développement de zlib. La compilation native ne
# se fait pas depuis Windows. Le programme exige une glibc au moins aussi récente que celle de cette machine.
set -euo pipefail
cd "$(dirname "$0")/.."

version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props)
id=io.github.ouicmoijim.RedTime
name=redtime-$version-linux-x64
root=artifacts/linux
out=$root/$name
rm -rf "$root"
mkdir -p "$out"

dotnet publish src/RedTime.Agent.Linux -c Release -r linux-x64 -o "$out/lib/redtime" --nologo -v quiet
dotnet publish src/RedTime.App.Linux -c Release -r linux-x64 -p:EmbedDotnet=true -o "$out/lib/redtime/ui" --nologo -v quiet
find "$out/lib" \( -name '*.pdb' -o -name '*.dbg' -o -name '*.xml' \) -delete
find "$out/lib" -type f -exec chmod 644 {} +
chmod 755 "$out/lib/redtime/redtime" "$out/lib/redtime/ui/redtime-ui"
[ ! -f "$out/lib/redtime/ui/createdump" ] || chmod 755 "$out/lib/redtime/ui/createdump"

share=$out/share
install -Dm644 packaging/linux/$id.desktop -t "$share/applications"
install -Dm644 packaging/linux/$id.metainfo.xml -t "$share/metainfo"
install -Dm644 assets/redtime.svg "$share/icons/hicolor/scalable/apps/$id.svg"
for size in 48 64 128 256; do
    install -Dm644 packaging/linux/icons/$size.png "$share/icons/hicolor/${size}x${size}/apps/$id.png"
done
extension=redtime@ouicmoijim.github.io
install -Dm644 packaging/gnome-extension/$extension/* -t "$share/gnome-shell/extensions/$extension"

licenses=$share/licenses/redtime
install -Dm644 LICENSE TRADEMARKS.md THIRD-PARTY-NOTICES.txt -t "$licenses"
dotnet=$(dirname "$(readlink -f "$(command -v dotnet)")")
install -m644 "$dotnet/LICENSE.txt" "$licenses/dotnet-LICENSE.txt"
install -m644 "$dotnet/ThirdPartyNotices.txt" "$licenses/dotnet-ThirdPartyNotices.txt"
packages=${NUGET_PACKAGES:-$HOME/.nuget/packages}
for package in skiasharp harfbuzzsharp; do
    notices=$(find "$packages/$package.nativeassets.linux" -name THIRD-PARTY-NOTICES.txt | sort | tail -n 1)
    install -m644 "$notices" "$licenses/$package-ThirdPartyNotices.txt"
done

install -m755 packaging/linux/install.sh "$out/install.sh"
tar -C "$root" --owner=0 --group=0 --sort=name -czf "$root/$name.tar.gz" "$name"
sum=$(sha256sum "$root/$name.tar.gz" | cut -d ' ' -f 1)
sed "s/@VERSION@/$version/; s/@SHA256@/$sum/" packaging/arch/PKGBUILD > "$root/PKGBUILD"
sed "s/@VERSION@/$version/" packaging/fedora/redtime.spec > "$root/redtime.spec"
echo "$root/$name.tar.gz ($(du -h "$root/$name.tar.gz" | cut -f 1))"
