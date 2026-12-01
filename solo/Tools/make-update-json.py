#!/usr/bin/env python3
"""서명된 업데이트 목록(update.json)을 만든다. release-download.sh가 부른다.

사용: make-update-json.py <버전> <주소 앞부분> <맥 zip> <윈도우 zip> <내보낼 파일>
개인 키: $WIZARD_UPDATE_KEY (기본 ~/.wizard-release/update_key.pem). 저장소에 올리지 않는다.
"""
import base64
import hashlib
import json
import os
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def entry(path, base):
    data = open(path, "rb").read()
    return {"url": base.rstrip("/") + "/" + os.path.basename(path), "size": len(data), "sha256": hashlib.sha256(data).hexdigest()}


def main():
    version, base, mac, win, out = sys.argv[1:6]
    key = os.environ.get("WIZARD_UPDATE_KEY") or os.path.expanduser("~/.wizard-release/update_key.pem")
    if not os.path.exists(key):
        sys.exit("서명 키가 없습니다: " + key)
    # 게임에 든 공개 키와 짝인지 먼저 본다(아니면 아무도 업데이트를 받지 못한다).
    mod = subprocess.check_output(["openssl", "rsa", "-in", key, "-noout", "-modulus"], stderr=subprocess.DEVNULL).decode().strip().split("=")[1]
    cfg = json.load(open(os.path.join(ROOT, "Assets/Resources/DataSolo/Update.json"), encoding="utf-8"))
    if base64.b64encode(bytes.fromhex(mod)).decode() != cfg["key_modulus"]:
        sys.exit("서명 키가 게임의 공개 키(DataSolo/Update.json)와 짝이 아닙니다")
    payload = json.dumps({"version": version, "files": {"mac": entry(mac, base), "windows": entry(win, base)}}).encode()
    sig = subprocess.run(["openssl", "dgst", "-sha256", "-sign", key], input=payload, stdout=subprocess.PIPE, check=True).stdout
    with open(out, "w") as f:
        json.dump({"payload": base64.b64encode(payload).decode(), "sig": base64.b64encode(sig).decode()}, f)
    print("update.json:", version, out)


main()
