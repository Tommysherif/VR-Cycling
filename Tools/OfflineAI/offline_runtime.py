"""Offline networking and model identity helpers (standard library only)."""
from __future__ import annotations

import ipaddress
import json
import os
from pathlib import Path
import socket

_installed = False
_PRIVATE = tuple(ipaddress.ip_network(x) for x in ("10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16", "fc00::/7"))


def local_address(host: str, *, binding: bool = False) -> bool:
    if str(host).lower() == "localhost":
        return True
    try:
        address = ipaddress.ip_address(str(host).split("%", 1)[0])
        if getattr(address, "ipv4_mapped", None):
            address = address.ipv4_mapped
        return address.is_loopback or any(address in net for net in _PRIVATE) or (binding and address.is_unspecified)
    except ValueError:
        return False


def enforce_offline() -> None:
    """Set SDK offline flags and deny public destinations before importing model SDKs.

    Literal private addresses are supported; arbitrary DNS names are rejected before
    resolution so model SDKs cannot leak queries or use public download endpoints.
    This process guard supplements local-files-only loading, not the OS firewall.
    """
    global _installed
    for key in ("HF_HUB_OFFLINE", "TRANSFORMERS_OFFLINE", "HF_DATASETS_OFFLINE", "HF_HUB_DISABLE_TELEMETRY", "DO_NOT_TRACK"):
        os.environ[key] = "1"
    os.environ["GRADIO_ANALYTICS_ENABLED"] = "False"
    os.environ["MODELSCOPE_OFFLINE"] = "1"
    if _installed:
        return
    original_connect = socket.socket.connect
    original_connect_ex = socket.socket.connect_ex
    original_resolve = socket.getaddrinfo

    def checked_connect(sock, address):
        if sock.family in (socket.AF_INET, socket.AF_INET6) and not local_address(address[0]):
            raise OSError("offline_policy_blocked")
        return original_connect(sock, address)

    def checked_connect_ex(sock, address):
        if sock.family in (socket.AF_INET, socket.AF_INET6) and not local_address(address[0]):
            raise OSError("offline_policy_blocked")
        return original_connect_ex(sock, address)

    def checked_resolve(host, *args, **kwargs):
        decoded = host.decode("ascii") if isinstance(host, bytes) else host
        if decoded is not None and not local_address(decoded, binding=True):
            raise OSError("offline_policy_blocked")
        return original_resolve(host, *args, **kwargs)

    socket.socket.connect = checked_connect
    socket.socket.connect_ex = checked_connect_ex
    socket.getaddrinfo = checked_resolve
    _installed = True


def model_identity(directory: Path) -> str:
    if not directory.is_dir():
        raise FileNotFoundError("model_directory_missing")
    manifest = directory / "offline_manifest.json"
    if not manifest.is_file():
        raise FileNotFoundError("model_manifest_missing_run_download_models")
    data = json.loads(manifest.read_text(encoding="utf-8"))
    repo, revision = data["repo_id"], data["revision"]
    if not isinstance(repo, str) or not isinstance(revision, str) or not revision or any(c in repo + revision for c in "\r\n"):
        raise ValueError("model_manifest_invalid")
    # Commit SHA is fixed by the explicit preparation/download command.
    return repo + "@" + revision
