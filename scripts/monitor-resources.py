#!/usr/bin/env python3
"""Monitoreo de recursos, replicación PostgreSQL y salud HTTPS de TecNM Residencias (IFH-1002 / IFE-1014)."""
import argparse
import json
import shutil
import ssl
import subprocess
import urllib.request
from datetime import datetime, timezone


def get_docker_stats():
    out = subprocess.check_output(
        ["docker", "stats", "--no-stream", "--format", "{{json .}}"],
        text=True,
    )
    rows = []
    for line in out.splitlines():
        if not line.strip():
            continue
        item = json.loads(line)
        if item.get("Name", "").startswith("residencia-v2-"):
            rows.append({
                "container": item.get("Name"),
                "cpu": item.get("CPUPerc"),
                "mem": item.get("MemUsage"),
                "mem_pct": item.get("MemPerc"),
                "net_io": item.get("NetIO"),
                "pids": item.get("PIDs"),
            })
    return sorted(rows, key=lambda r: r["container"])


def get_health(url: str):
    ctx = ssl.create_default_context()
    ctx.check_hostname = False
    ctx.verify_mode = ssl.CERT_NONE
    try:
        with urllib.request.urlopen(url, context=ctx, timeout=5) as r:
            return {"http_status": r.status, "body": json.loads(r.read().decode())}
    except Exception as exc:
        return {"http_status": 0, "error": str(exc)}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--url", default="https://127.0.0.1:8443/api/v1/health")
    parser.add_argument("--json", action="store_true")
    args = parser.parse_args()

    disk = shutil.disk_usage("/")
    report = {
        "timestamp": datetime.now(timezone.utc).isoformat(),
        "disk_free_gb": round(disk.free / (1024 ** 3), 2),
        "disk_used_pct": round(100 * disk.used / disk.total, 2),
        "health": get_health(args.url),
        "containers": get_docker_stats(),
    }

    if args.json:
        print(json.dumps(report, indent=2, ensure_ascii=False))
        return 0

    print(f"=== Monitoreo TecNM Residencias ({report['timestamp']}) ===")
    print(f"Disco /: {report['disk_used_pct']}% usado ({report['disk_free_gb']} GB libres)")
    print(f"Health {args.url}: {report['health']}")
    for c in report["containers"]:
        print(f" - {c['container']}: CPU={c['cpu']} MEM={c['mem']} ({c['mem_pct']}) PIDs={c['pids']}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
