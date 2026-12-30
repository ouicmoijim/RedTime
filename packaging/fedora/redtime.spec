# Met en paquet l'archive fabriquée par build/publish-linux.sh. Le programme n'est pas recompilé ici : les paquets
# NuGet demandent Internet, que les machines de compilation de Fedora n'ont pas.
%global debug_package %{nil}
%global __strip /bin/true
%global app_id io.github.ouicmoijim.RedTime
# Ce que contient le dossier du programme ne sert qu'à lui.
%global __provides_exclude_from ^%{_prefix}/lib/redtime/.*$
%global __requires_exclude ^liblttng-ust\\.so.*$

%{!?app_version: %global app_version @VERSION@}

Name:           redtime
Version:        %{app_version}
Release:        1%{?dist}
Summary:        See how long you spend on your games and apps
License:        MIT AND Apache-2.0 AND BSD-3-Clause AND OFL-1.1
URL:            https://github.com/ouicmoijim/RedTime
Source0:        %{url}/releases/download/v%{version}/redtime-%{version}-linux-x64.tar.gz
ExclusiveArch:  x86_64

BuildRequires:  desktop-file-utils
BuildRequires:  libappstream-glib
Requires:       hicolor-icon-theme
# Chargés par la fenêtre pendant qu'elle tourne : rpm ne peut pas les deviner.
Requires:       libicu
Requires:       fontconfig
Requires:       libX11
Requires:       libICE
Requires:       libSM
Requires:       libXi
Requires:       libXcursor
Requires:       libXrandr
Recommends:     xorg-x11-server-Xwayland

%description
RedTime measures the time you spend on games and apps, whichever way you start
them. It runs quietly in the background and opens to show statistics by day,
week, month and year. Nothing leaves your computer.

%prep
%autosetup -n redtime-%{version}-linux-x64

%build

%install
install -d %{buildroot}%{_prefix}/lib %{buildroot}%{_bindir} %{buildroot}%{_datadir}
cp -a lib/redtime %{buildroot}%{_prefix}/lib/redtime
cp -a share/applications share/icons share/metainfo share/gnome-shell %{buildroot}%{_datadir}/
ln -s ../lib/redtime/redtime %{buildroot}%{_bindir}/redtime

%check
desktop-file-validate %{buildroot}%{_datadir}/applications/%{app_id}.desktop
appstream-util validate-relax --nonet %{buildroot}%{_datadir}/metainfo/%{app_id}.metainfo.xml

%files
%license share/licenses/redtime/*
%{_bindir}/redtime
%{_prefix}/lib/redtime/
%{_datadir}/applications/%{app_id}.desktop
%{_datadir}/icons/hicolor/*/apps/%{app_id}.*
%{_datadir}/metainfo/%{app_id}.metainfo.xml
%dir %{_datadir}/gnome-shell
%dir %{_datadir}/gnome-shell/extensions
%{_datadir}/gnome-shell/extensions/redtime@ouicmoijim.github.io/
