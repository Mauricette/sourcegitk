Name: sourcegitk
Version: %_version
Release: 1
Summary: GitKraken-like fork of the SourceGit Git GUI client
License: MIT
URL: https://github.com/Mauricette/sourcegitk
Source: https://github.com/Mauricette/sourcegitk/archive/refs/tags/v%_version.tar.gz
Requires: libX11.so.6()(%{__isa_bits}bit)
Requires: libSM.so.6()(%{__isa_bits}bit)
Requires: libicu
Requires: xdg-utils

%define _build_id_links none

%description
GitKraken-like fork of the SourceGit Git GUI client

%install
mkdir -p %{buildroot}/opt/sourcegitk
mkdir -p %{buildroot}/%{_bindir}
mkdir -p %{buildroot}/usr/share/applications
mkdir -p %{buildroot}/usr/share/icons
cp -f %{_topdir}/../../SourceGit/* %{buildroot}/opt/sourcegitk/
ln -rsf %{buildroot}/opt/sourcegitk/sourcegitk %{buildroot}/%{_bindir}
cp -r %{_topdir}/../_common/applications %{buildroot}/%{_datadir}
cp -r %{_topdir}/../_common/icons %{buildroot}/%{_datadir}
chmod 755 %{buildroot}/%{_datadir}/applications/sourcegitk.desktop

%files
%dir /opt/sourcegitk/
/opt/sourcegitk/*
/usr/share/applications/sourcegitk.desktop
/usr/share/icons/*
%{_bindir}/sourcegitk

%changelog
# skip
