# Проверка журналирования переходов STATE 1/0 в MicServer:
# 1) STATE 1 дважды подряд (повтор не должен логироваться), STATE 0 дважды → одна запись на переход;
# 2) отключение клиента при активном микрофоне → запись «сессия завершена».
import json
import socket
import struct
import sys
import time

PORT = int(sys.argv[1]) if len(sys.argv) > 1 else 47800


def frame(ftype, seq, payload=b""):
    return b"MB" + bytes([1, ftype]) + struct.pack("<II", seq, len(payload)) + payload


def hello(device):
    return frame(
        1,
        0,
        json.dumps(
            {
                "app": "MicStateProbe",
                "version": "1.1.0",
                "device": device,
                "sampleRate": 48000,
                "channels": 1,
                "bits": 16,
                "frameSamples": 960,
            }
        ).encode("utf-8"),
    )


def connect(device):
    s = socket.create_connection(("127.0.0.1", PORT), timeout=5)
    s.settimeout(3)
    s.sendall(hello(device))
    # читаем HELLO_ACK (пропуская PING, если попадётся)
    deadline = time.time() + 3
    while time.time() < deadline:
        hdr = b""
        while len(hdr) < 12:
            chunk = s.recv(12 - len(hdr))
            if not chunk:
                raise RuntimeError("closed before HELLO_ACK")
            hdr += chunk
        typ = hdr[3]
        length = struct.unpack("<II", hdr[4:12])[1]
        payload = b""
        while len(payload) < length:
            payload += s.recv(length - len(payload))
        if typ == 2:
            data = json.loads(payload.decode("utf-8"))
            if not data.get("ok"):
                raise RuntimeError("HELLO_ACK not ok: " + str(data))
            return s, payload
    raise RuntimeError("no HELLO_ACK")


# 1) повторные STATE без изменения состояния
s, _ = connect("Repeat-State-Phone")
seq = 1
s.sendall(frame(4, seq, b"\x01")); seq += 1   # STATE 1
time.sleep(0.15)
s.sendall(frame(4, seq, b"\x01")); seq += 1   # повтор STATE 1 — без новой записи
time.sleep(0.35)
s.sendall(frame(4, seq, b"\x00")); seq += 1   # STATE 0
time.sleep(0.15)
s.sendall(frame(4, seq, b"\x00")); seq += 1   # повтор STATE 0 — без новой записи
time.sleep(0.35)
s.sendall(frame(8, seq, b""))                 # BYE
s.close()
time.sleep(0.5)

# 2) обрыв соединения при активном микрофоне
s2, _ = connect("Abort-State-Phone")
s2.sendall(frame(4, 1, b"\x01")); seq = 2
time.sleep(0.4)
s2.setsockopt(socket.SOL_SOCKET, socket.SO_LINGER, struct.pack("hh", 1, 0))
s2.close()
time.sleep(0.6)

print("probe done")
