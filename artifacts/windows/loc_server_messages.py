# Проверка локализации сообщений сервера MicBridge (ERROR / HELLO_ACK message):
# клиент на Python шлёт HELLO/ошибочные кадры и печатает JSON-ответы сервера.
import json
import socket
import struct
import sys
import time

HOST = "127.0.0.1"
PORT = int(sys.argv[1]) if len(sys.argv) > 1 else 47800
OUT = sys.argv[2] if len(sys.argv) > 2 else "loc_server_messages.txt"


def frame(ftype, seq, payload=b""):
    return b"MB" + bytes([1, ftype]) + struct.pack("<II", seq, len(payload)) + payload


def recv_frame(sock):
    hdr = b""
    while len(hdr) < 12:
        chunk = sock.recv(12 - len(hdr))
        if not chunk:
            return None
        hdr += chunk
    typ = hdr[3]
    _seq, length = struct.unpack("<II", hdr[4:12])
    payload = b""
    while len(payload) < length:
        chunk = sock.recv(length - len(payload))
        if not chunk:
            break
        payload += chunk
    return typ, payload


def hello_payload(sample_rate=48000):
    return json.dumps(
        {
            "app": "Probe",
            "version": "1.0.0",
            "device": "Probe-Phone",
            "sampleRate": sample_rate,
            "channels": 1,
            "bits": 16,
            "frameSamples": 960,
        }
    ).encode("utf-8")


def connect_send(raw):
    sock = socket.create_connection((HOST, PORT), timeout=5)
    sock.settimeout(3)
    sock.sendall(raw)
    return sock


def read_until_reply(sock):
    replies = []
    try:
        while True:
            f = recv_frame(sock)
            if f is None:
                break
            replies.append(f)
            if f[0] in (2, 7):
                break
    except Exception as exc:  # timeout/close
        replies.append(("err", str(exc)))
    return replies


lines = []
cases = []

c = connect_send(frame(1, 0, hello_payload(44100)))
cases.append(("unsupported_audio", read_until_reply(c)))
c.close()
time.sleep(0.2)

c = connect_send(frame(1, 0, b"{bad json"))
cases.append(("bad_hello_invalid_json", read_until_reply(c)))
c.close()
time.sleep(0.2)

c = connect_send(frame(1, 0, json.dumps({"app": "Probe", "version": "1.0.0", "device": "X"}).encode("utf-8")))
cases.append(("bad_hello_missing_audio_fields", read_until_reply(c)))
c.close()
time.sleep(0.2)

c = connect_send(b"XY" + bytes([1, 1]) + struct.pack("<II", 0, 0))
cases.append(("protocol_error_bad_magic", read_until_reply(c)))
c.close()
time.sleep(0.2)

# busy: первая сессия активна, вторая получает отказ
first = connect_send(frame(1, 0, hello_payload()))
first_reply = read_until_reply(first)
second = connect_send(frame(1, 0, hello_payload()))
second_reply = read_until_reply(second)
second.close()
cases.append(("busy_second_client", second_reply))
# закрываем первую сессию BYE
first.sendall(frame(8, 1, b""))
first.close()
time.sleep(0.3)

for name, replies in cases:
    for typ, payload in replies:
        if typ in (2, 7):
            data = json.loads(payload.decode("utf-8"))
            lines.append(f"{name}: type={typ} {json.dumps(data, ensure_ascii=False)}")
        else:
            lines.append(f"{name}: {typ} {payload}")

with open(OUT, "w", encoding="utf-8") as fh:
    fh.write("\n".join(lines) + "\n")
print("\n".join(lines).encode("ascii", "backslashreplace").decode("ascii"))
