#!/usr/bin/env bash
set -eu
cd "$(dirname "$0")"
export JAVA_HOME="${JAVA_HOME:?Configure JAVA_HOME}"
export PATH="$JAVA_HOME/bin:$PATH"
tools="$ANDROID_HOME/build-tools/34.0.0"
sdk="$ANDROID_HOME/platforms/android-34/android.jar"
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
mkdir -p "$tmp/classes" "$tmp/assets"
cp remote.html "$tmp/assets"
"$tools/aapt" package -f -M android/AndroidManifest.xml -S android/res -I "$sdk" -A "$tmp/assets" -F "$tmp/base.apk"
javac -encoding UTF-8 --release 8 -classpath "$sdk" -d "$tmp/classes" android/Main.java
"$tools/d8" --release --min-api 24 --lib "$sdk" --output "$tmp" "$tmp"/classes/co/pcboss/control/*.class
(cd "$tmp"; zip -q base.apk classes.dex)
"$tools/zipalign" -f 4 "$tmp/base.apk" "$tmp/ready.apk"
: "${STOREPASS:?Configure STOREPASS}"
: "${KEYSTORE:?Configure KEYSTORE}"
"$tools/apksigner" sign --ks "$KEYSTORE" --ks-pass env:STOREPASS --out ../PCBoss-Voz.apk "$tmp/ready.apk"
"$tools/apksigner" verify --verbose ../PCBoss-Voz.apk
"$tools/aapt" dump badging ../PCBoss-Voz.apk | head -14
