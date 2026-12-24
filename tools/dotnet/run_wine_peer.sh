#!/usr/bin/env bash
# Private native mixed-peer lab. Run at the repository root on an isolated X11 display.
# Arguments: cleanroom role, new private output, external Wine launcher, optional host NET.
set -euo pipefail
umask 077
if [[ $# -lt 3 || $# -gt 4 || ! -x $3 || ( $1 != host && $1 != join ) || ( $# == 4 && $1 != host ) ]]; then
    echo "usage: $0 host|join OUTPUT WINE-LAUNCHER [HOST.NET]" >&2
    exit 2
fi
: "${DISPLAY:?Use a private X11 display}"
if [[ -z ${M6_PARENT_NETWORK:-} ]]; then
    M6_PARENT_NETWORK=$(readlink /proc/self/ns/net)
    export M6_PARENT_NETWORK
    exec unshare --user --map-root-user --net --pid --mount-proc --fork --kill-child bash "$0" "$@"
fi
# Never tune a shared network. The fresh PID namespace owns the entire run.
test "$$" = 1
test "$(readlink /proc/self/ns/net)" != "$M6_PARENT_NETWORK"
ip link set lo up
out=$(realpath -m "$2")
mkdir -m700 "$out"
touch "$out/run-start"
peer=$(realpath "$3")
desktop=(python3 tools/dotnet/run_lobby_desktop.py --output "$out/ui" --external "$1")
options=()
if [[ -n ${M6_RIVERS:-} ]]; then options+=(--rivers "$M6_RIVERS"); fi
if [[ -n ${M6_PLAYER_SCRIPT:-} ]]; then
    options+=(--player-script "$M6_PLAYER_SCRIPT"
        --desktop src/OpenCiv2.Desktop.Automation/bin/Release/net11.0/OpenCiv2.Desktop.Automation)
fi
if [[ -n ${M6_PLAYER_STEPS:-} ]]; then
    : "${M6_PLAYER_SCRIPT:?Set a player script for step mode}"
    options+=(--player-steps "$M6_PLAYER_STEPS")
fi
desktop+=("${options[@]}")
# Reverse LAN trials use the same private interfaces, with Wine hosting.
lan_join=0
if [[ $1 == join && ${M6_JOIN_LAN:-} == 1 ]]; then
    lan_join=1
fi
if [[ $1 == host || $lan_join == 1 ]]; then
    ip link add cleanroom type veth peer name original
    ip addr add 192.0.2.10/24 brd + dev cleanroom
    if [[ $lan_join == 1 && ${M6_SECOND_GUEST:-} == 1 ]]; then
        ip addr add 192.0.2.11/24 brd + dev cleanroom
    fi
    ip link set cleanroom up
    ip route add default dev cleanroom
    desktop+=(--lan --bind-address 192.0.2.10)
    if [[ $# == 4 ]]; then desktop+=(--load-net "$4"); fi
    unshare --net bash -ec '
        ip link set lo up
        touch "$2/namespace-ready"
        until ip link show original >/dev/null 2>&1; do sleep .1; done
        ip addr add 192.0.2.20/24 brd + dev original
        ip link set original up
        ip route add default dev original
        echo "4096 120000 33554432" > /proc/sys/net/ipv4/tcp_rmem
        # Keep the veth pair intact across one abrupt loss and return.
        # Opt in before dropping the original. The launcher owns game
        # shutdown and must use separate stop markers for its two runs.
        "$1"
        if [[ -e $2/restart ]]; then
            touch "$2/peer-stopped"
            until [[ -e $2/restart-ready ]]; do
                [[ ! -e $2/ui/stop ]] || exit 0
                sleep .2
            done
            export M6_PEER_RESTART=1
            exec "$1"
        fi
    ' bash "$peer" "$out" &
    game=$!
    until [[ -e $out/namespace-ready ]]; do kill -0 "$game"; sleep .1; done
    ip link set original netns "$game"
else
    echo "4096 120000 33554432" > /proc/sys/net/ipv4/tcp_rmem
    if [[ ${M6_SECOND_GUEST:-} == 1 ]]; then
        desktop+=(--bind-address 127.0.0.2)
    fi
    "$peer" &
    game=$!
fi
if [[ $1 == join ]]; then
    echo "At Available Players run: touch '$out/ready'"
    until [[ -e $out/ready ]]; do kill -0 "$game"; sleep .2; done
fi
second=
if [[ $1 == join && ${M6_SECOND_GUEST:-} == 1 ]]; then
    # Serialize UI setup on the shared X display. Open the gate only after
    # the first registration is visible in the original's lobby.
    (
        until [[ -e $out/second-ready ]]; do
            [[ ! -e $out/ui/stop ]] || exit 0
            kill -0 "$game"
            sleep .2
        done
        mkdir "$out/second"
        address=(--bind-address 127.0.0.3)
        if [[ $lan_join == 1 ]]; then address=(--lan --bind-address 192.0.2.11); fi
        GTK_IM_MODULE=gtk-im-context-simple OPENCIV2_NETWORK_CAPTURE="$out/second" \
            python3 tools/dotnet/run_lobby_desktop.py --output "$out/second/ui" --external join \
            --second-guest "${address[@]}" "${options[@]}"
    ) &
    second=$!
    echo "After the first player connects run: touch '$out/second-ready'"
fi
GTK_IM_MODULE=gtk-im-context-simple OPENCIV2_NETWORK_CAPTURE="$out" "${desktop[@]}"
if [[ -n ${second:-} ]]; then wait "$second"; fi
# An opt-in second desktop uses a fresh process, storage and capture directory.
# With a cleanroom first host this tests rejoining after promoting the original.
if [[ -e $out/rejoin ]]; then
    echo "When the original is ready for a running join: touch '$out/rejoin-ready'"
    until [[ -e $out/rejoin-ready ]]; do kill -0 "$game"; sleep .2; done
    mkdir "$out/reconnected"
    retry=(python3 tools/dotnet/run_lobby_desktop.py --output "$out/reconnected/ui" --external join)
    retry+=("${options[@]}")
    if [[ $1 == host || $lan_join == 1 ]]; then retry+=(--lan --bind-address 192.0.2.10); fi
    GTK_IM_MODULE=gtk-im-context-simple OPENCIV2_NETWORK_CAPTURE="$out/reconnected" "${retry[@]}"
fi
wait "$game"
