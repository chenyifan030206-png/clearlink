#!/bin/bash
set -eu
echo "namespace,trial,process_ms,result,local,remote,family"
for topology in v4 v6 dual blocked; do
    unshare -n bash tools/topology.sh "$topology" "$1"
done
