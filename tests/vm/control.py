"""Drive only the QEMU test guest through local Unix sockets."""
import json
import pathlib
import socket
import subprocess
import time

root = pathlib.Path("vm-control")
seen = set()
deadline = time.monotonic() + 45 * 60
next_health_check = 0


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
    if time.monotonic() >= next_health_check:
        running = subprocess.check_output(
            ["docker", "inspect", "-f", "{{.State.Running}}", "keyboard-guest"], text=True)
        if running.strip() != "true":
            raise SystemExit("Disposable guest stopped before test completion")
        subprocess.run(["docker", "logs", "--tail", "2", "keyboard-guest"], check=True)
        next_health_check = time.monotonic() + 60
    path = root / "guest.log"
    log = path.read_text(errors="replace") if path.exists() else ""
    if "FAIL " in log:
        raise SystemExit(log)
    if "PASS guest" in log:
        assert seen == {"capture", "baseline", "locked", "external", "restore", "child", "crash-recovery"}
        print(log)
        break
    for phase in ("capture", "baseline", "locked", "external", "restore", "child", "crash-recovery"):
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
