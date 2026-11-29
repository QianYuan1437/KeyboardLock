"""Drive only the QEMU test guest through local Unix sockets."""
import json
import pathlib
import socket
import time

root = pathlib.Path("vm-control")
seen = set()
deadline = time.monotonic() + 45 * 60


def execute(command, args=None):
    with socket.socket(socket.AF_UNIX) as sock:
        sock.settimeout(5)
        sock.connect(str(root / "monitor"))
        stream = sock.makefile("rwb", buffering=0)
        stream.readline()  # QMP greeting
        for name, values in [("qmp_capabilities", {}), (command, args or {})]:
            stream.write(json.dumps({"execute": name, "arguments": values}).encode() + b"\n")
            while True:
                result = json.loads(stream.readline())
                if "error" in result:
                    raise RuntimeError(result)
                if "return" in result:
                    break


def press():
    execute("send-key", {"keys": [{"type": "qcode", "data": "f6"}], "hold-time": 200})


while time.monotonic() < deadline:
    path = root / "guest.log"
    log = path.read_text(errors="replace") if path.exists() else ""
    if "FAIL " in log:
        raise SystemExit(log)
    if "PASS guest" in log:
        assert seen == {"baseline", "locked", "external", "restore"}
        print(log)
        break
    for phase in ("baseline", "locked", "external", "restore"):
        if phase in seen or "PHASE " + phase not in log:
            continue
        seen.add(phase)
        print("Testing", phase, flush=True)
        if phase == "external":
            execute("device_add", {"driver": "usb-kbd", "id": "overlay", "bus": "keybus.0"})
            time.sleep(7)
        if phase == "restore":
            execute("device_del", {"id": "overlay"})
            time.sleep(3)
        press()
    time.sleep(.15)
else:
    raise SystemExit("Guest timed out. Last serial output:\n" + log)
