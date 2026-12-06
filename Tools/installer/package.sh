#!/usr/bin/env bash
# Packages the Unity builds in Builds/ for release:
#   Windows  The-Shift-<version>-Windows.zip, The-Shift-<version>-Windows-Setup.exe (NSIS installer)
#   Linux    The-Shift-<version>-Linux.zip, The-Shift-<version>-Linux-x86_64.AppImage, The-Shift-<version>-Linux-amd64.deb
#   Web      The-Shift-<version>-Web.zip
#
# Usage: Tools/installer/package.sh [version] [Windows] [Linux] [Web]
#   version defaults to bundleVersion in ProjectSettings; no platforms means all three.
#   OUT_DIR sets where the packages go (default Builds/release).
#   MAKENSIS, APPIMAGETOOL and NSISDIR point at the tools when they are not on PATH.
# Needs zip, makensis (Windows), appimagetool and dpkg-deb (Linux). Run it on Linux (or WSL).
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
INSTALLER="$ROOT/Tools/installer"
OUT_DIR="${OUT_DIR:-$ROOT/Builds/release}"
MAKENSIS="${MAKENSIS:-makensis}"
APPIMAGETOOL="${APPIMAGETOOL:-appimagetool}"

PRODUCT="The Shift"
PACKAGE="the-shift"
PUBLISHER="Ibo Umbrel"
MAINTAINER="Ibo Umbrel <ibo-umbrel@users.noreply.github.com>"
HOMEPAGE="https://github.com/ibo-umbrel/TheShift"
SUMMARY="A voxel climb across floating sky islands at sunset"

VERSION="${1:-}"
if [ -z "$VERSION" ]
then
    VERSION="$(sed -n 's/^  bundleVersion: //p' "$ROOT/ProjectSettings/ProjectSettings.asset" | tr -d '\r')"
fi
[ $# -gt 0 ] && shift
PLATFORMS=("$@")
[ ${#PLATFORMS[@]} -eq 0 ] && PLATFORMS=(Windows Linux Web)

# Installers need a numeric version; a dev build ("dev") gets 0.0.0.
if [[ "$VERSION" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]]
then
    NUMERIC_VERSION="$VERSION"
    DEB_VERSION="$VERSION"
else
    NUMERIC_VERSION="0.0.0"
    DEB_VERSION="0.0.0~$(echo "$VERSION" | tr -c 'A-Za-z0-9.+~\n' '.')"
fi

WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT
mkdir -p "$OUT_DIR"
OUT_DIR="$(cd "$OUT_DIR" && pwd)"

log()
{
    echo "[package] $*"
}

# Copies a build into a clean folder: no Unity backup or debug folders, plain file permissions.
stage()
{
    local source="$ROOT/Builds/$1"
    local target="$2"
    if [ ! -d "$source" ]
    then
        echo "error: $source does not exist; build it with Unity first" >&2
        exit 1
    fi
    mkdir -p "$target"
    cp -R "$source/." "$target/"
    rm -rf "$target"/*_BackUpThisFolder_ButDontShipItWithYourGame "$target"/*_BurstDebugInformation_DoNotShip
    chmod -R u=rwX,go=rX "$target"
}

make_zip()
{
    local folder="$1"
    local name="$2"
    rm -f "$OUT_DIR/$name"
    (cd "$folder" && zip -qr -X "$OUT_DIR/$name" .)
    log "$name"
}

package_windows()
{
    local game="$WORK/windows"
    stage Windows "$game"
    make_zip "$game" "The-Shift-$VERSION-Windows.zip"

    # The uninstaller removes only what the installer put there: one line per top-level file and folder.
    local list="$WORK/game-files.nsh"
    : > "$list"
    for entry in "$game"/*
    do
        local name
        name="$(basename "$entry")"
        if [ -d "$entry" ]
        then
            printf 'RMDir /r "$INSTDIR\\%s"\n' "$name" >> "$list"
        else
            printf 'Delete "$INSTDIR\\%s"\n' "$name" >> "$list"
        fi
    done

    local size_kb
    size_kb="$(du -sk "$game" | cut -f1)"
    local name="The-Shift-$VERSION-Windows-Setup.exe"
    "$MAKENSIS" -V2 -NOCD \
        "-DPRODUCT=$PRODUCT" \
        "-DPUBLISHER=$PUBLISHER" \
        "-DHOMEPAGE=$HOMEPAGE" \
        "-DVERSION=$VERSION" \
        "-DNUMERIC_VERSION=$NUMERIC_VERSION.0" \
        "-DSOURCE_DIR=$game" \
        "-DGAME_FILES=$list" \
        "-DSIZE_KB=$size_kb" \
        "-DICON=$INSTALLER/windows/the-shift.ico" \
        "-DOUTFILE=$OUT_DIR/$name" \
        "$INSTALLER/windows/TheShift.nsi"
    log "$name"
}

# Lays out the menu entry and icon under a usr/share tree.
install_desktop_entry()
{
    local share="$1"
    install -Dm644 "$INSTALLER/linux/$PACKAGE.desktop" "$share/applications/$PACKAGE.desktop"
    install -Dm644 "$ROOT/docs/press/icon-512.png" "$share/icons/hicolor/512x512/apps/$PACKAGE.png"
}

package_linux()
{
    local game="$WORK/linux"
    stage Linux "$game"
    chmod 755 "$game/TheShift.x86_64"
    make_zip "$game" "The-Shift-$VERSION-Linux.zip"

    # AppImage: one file that runs the game in place, nothing to install.
    local appdir="$WORK/AppDir"
    mkdir -p "$appdir/usr/lib"
    cp -R "$game" "$appdir/usr/lib/$PACKAGE"
    install -m755 "$INSTALLER/linux/AppRun" "$appdir/AppRun"
    install_desktop_entry "$appdir/usr/share"
    cp "$INSTALLER/linux/$PACKAGE.desktop" "$appdir/$PACKAGE.desktop"
    cp "$ROOT/docs/press/icon-512.png" "$appdir/$PACKAGE.png"
    ln -s "$PACKAGE.png" "$appdir/.DirIcon"
    local appimage="The-Shift-$VERSION-Linux-x86_64.AppImage"
    rm -f "$OUT_DIR/$appimage"
    # Extract-and-run lets appimagetool work without FUSE (containers, CI, WSL).
    ARCH=x86_64 APPIMAGE_EXTRACT_AND_RUN=1 VERSION="$VERSION" "$APPIMAGETOOL" --no-appstream "$appdir" "$OUT_DIR/$appimage" > "$WORK/appimagetool.log" 2>&1 \
        || { cat "$WORK/appimagetool.log" >&2; exit 1; }
    log "$appimage"

    # Debian package: the game in /opt/the-shift, a the-shift command and a menu entry.
    local deb="$WORK/deb"
    mkdir -p "$deb/opt" "$deb/usr/bin" "$deb/DEBIAN"
    cp -R "$game" "$deb/opt/$PACKAGE"
    install -m755 "$INSTALLER/linux/the-shift-launcher.sh" "$deb/usr/bin/$PACKAGE"
    install_desktop_entry "$deb/usr/share"
    local installed_kb
    installed_kb="$(du -sk "$deb" | cut -f1)"
    cat > "$deb/DEBIAN/control" <<EOF
Package: $PACKAGE
Version: $DEB_VERSION
Section: games
Priority: optional
Architecture: amd64
Installed-Size: $installed_kb
Maintainer: $MAINTAINER
Homepage: $HOMEPAGE
Depends: libc6 (>= 2.27), libgcc-s1, libgl1, libcairo2, libdbus-1-3, libglib2.0-0, libpango-1.0-0, libpangocairo-1.0-0, libwayland-client0, libwayland-cursor0
Recommends: libx11-6, libxcursor1, libxrandr2, libxi6, libasound2t64 | libasound2 | libpulse0
Description: $SUMMARY
 Mine the floating islands for blocks, build bridges and stairs across the
 gaps, and climb to the column of light on the summit. Two levels: a short
 first climb, then a longer one across more islands.
EOF
    local debname="The-Shift-$VERSION-Linux-amd64.deb"
    rm -f "$OUT_DIR/$debname"
    dpkg-deb --root-owner-group -Zxz --build "$deb" "$OUT_DIR/$debname" > /dev/null
    log "$debname"
}

package_web()
{
    local game="$WORK/web"
    stage Web "$game"
    make_zip "$game" "The-Shift-$VERSION-Web.zip"
}

for platform in "${PLATFORMS[@]}"
do
    case "$platform" in
        Windows) package_windows ;;
        Linux) package_linux ;;
        Web) package_web ;;
        *) echo "error: unknown platform '$platform' (Windows, Linux or Web)" >&2; exit 1 ;;
    esac
done
log "done: version $VERSION in $OUT_DIR"
