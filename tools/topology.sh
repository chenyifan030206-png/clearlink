#!/bin/bash
# Run inside an ephemeral Linux network namespace only.
set -eu
if [[ "$(readlink /proc/self/ns/net)" == "$(readlink /proc/1/ns/net)" ]] || [[ -n "$(ip -o link show | grep -v ' lo:' || true)" ]]; then
    echo "Use unshare -n with only lo" >&2
    exit 1
fi
ip link set lo up
ip link add lab type dummy
ip link set lab up
case "$1" in
  v4|blocked) ip addr add 10.77.0.1/24 dev lab ;;
  v6) ip -6 addr add fd77::1/64 dev lab nodad ;;
  dual) ip addr add 10.77.0.1/24 dev lab; ip -6 addr add fd77::1/64 dev lab nodad ;;
  *) exit 2 ;;
esac
if [[ $1 == blocked ]]; then
    tc qdisc add dev lo root netem loss 100%
fi
exec setpriv --reuid=nobody --regid=nogroup --clear-groups python3 tools/probe_runs.py "$1" "$2"
