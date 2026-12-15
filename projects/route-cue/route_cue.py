"""RouteCue live receiver and shared learned-route predictor."""

import argparse
from collections import defaultdict
from concurrent.futures import ThreadPoolExecutor
import csv
from dataclasses import dataclass
from datetime import datetime, timedelta
from http.server import BaseHTTPRequestHandler, HTTPServer
import io
import json
import math
import os
from pathlib import Path
import socket
import sys
import time
import wave

import numpy as np


RADIUS = 6_371_000
MATCH_METRES = 15
MATCH_RADIANS = math.radians(30)
MIN_SPEED = 2.0
IDLE_SECONDS = 60
COOLDOWN_SECONDS = 6
LOOKAHEAD = np.arange(1.0, 4.01, 0.25)
DEFAULT_THRESHOLD = 0.8
DEFAULT_VOLUME = 0.35
LEFT, RIGHT = 1, -1


@dataclass(frozen=True, slots=True)
class Fix:
    timestamp: float
    lat: float
    lon: float
    speed: float | None = None
    bearing: float | None = None


def local_xy(lat, lon, lat0, lon0):
    east = np.radians((lon - lon0 + 180) % 360 - 180) * RADIUS
    north = np.radians(lat - lat0) * RADIUS
    return east * math.cos(math.radians(lat0)), north


def smooth_edge(values, width):
    padded = np.pad(values, width // 2, mode="edge")
    return np.convolve(padded, np.ones(width) / width, mode="valid")


class LearnedTrack:
    def __init__(self, origin, distance, east, north, heading, curvature):
        self.origin = origin
        self.distance = distance
        self.east = east
        self.north = north
        self.heading = heading
        self.curvature = curvature
        self.cells = defaultdict(list)
        for i, (x, y) in enumerate(zip(east, north)):
            self.cells[self.cell(x, y)].append(i)

    @staticmethod
    def cell(x, y):
        return math.floor(x / MATCH_METRES), math.floor(y / MATCH_METRES)

    @classmethod
    def from_positions(cls, lat, lon, smoothing=1):
        if len(lat) < 3:
            return None
        origin = float(lat[0]), float(lon[0])
        east, north = local_xy(np.asarray(lat), np.asarray(lon), *origin)
        if smoothing > 1:
            east = smooth_edge(east, smoothing)
            north = smooth_edge(north, smoothing)
        arc = np.r_[0, np.cumsum(np.hypot(np.diff(east), np.diff(north)))]
        step = 2.0
        if arc[-1] < 2 * step:
            return None
        distance = np.arange(0, arc[-1], step)
        east = np.interp(distance, arc, east)
        north = np.interp(distance, arc, north)
        heading = np.unwrap(np.arctan2(np.gradient(north), np.gradient(east)))
        # At 2 m spacing, smooth heading over 20 m and curvature over 12 m.
        curvature = np.gradient(smooth_edge(heading, 11), step)
        return cls(origin, distance, east, north, heading, smooth_edge(curvature, 7))

    def match(self, fix, heading):
        x, y = local_xy(fix.lat, fix.lon, *self.origin)
        cx, cy = self.cell(x, y)
        indices = [
            index
            for ix in range(cx - 1, cx + 2)
            for iy in range(cy - 1, cy + 2)
            for index in self.cells.get((ix, iy), ())
        ]
        if not indices:
            return None
        distance_sq = (self.east[indices] - x) ** 2 + (self.north[indices] - y) ** 2
        angle = (self.heading[indices] - heading + math.pi) % math.tau - math.pi
        valid = (distance_sq <= MATCH_METRES ** 2) & (np.abs(angle) <= MATCH_RADIANS)
        if not valid.any():
            return None
        return indices[int(np.argmin(np.where(valid, distance_sq, np.inf)))]

    def vote(self, index, speed, threshold):
        future = self.distance[index] + speed * LOOKAHEAD
        curvature = np.interp(future, self.distance, self.curvature, right=0.0)
        speed_limit = np.sqrt(2.0 / np.maximum(np.abs(curvature), 1e-12))
        predicted = np.minimum(speed, speed_limit) ** 2 * curvature
        peak = predicted[np.argmax(np.abs(predicted))]
        if abs(peak) < threshold:
            return 0
        return LEFT if peak > 0 else RIGHT


class Predictor:
    def __init__(self, tracks, threshold=DEFAULT_THRESHOLD):
        self.tracks = tracks
        self.threshold = threshold
        self.previous = None
        self.last_cue = -math.inf

    def update(self, fix, cue_clock=None, allow_cue=True):
        previous = self.previous
        self.previous = fix
        clock = fix.timestamp if cue_clock is None else cue_clock
        speed = fix.speed
        heading = None if fix.bearing is None else math.radians(90 - fix.bearing)
        if previous is not None:
            elapsed = fix.timestamp - previous.timestamp
            if 0 < elapsed < IDLE_SECONDS:
                east, north = local_xy(fix.lat, fix.lon, previous.lat, previous.lon)
                distance = math.hypot(east, north)
                if speed is None:
                    speed = distance / elapsed
                if heading is None and distance > 0:
                    heading = math.atan2(north, east)
        if speed is None or speed < MIN_SPEED or heading is None:
            return 0, 0

        # Straight segments also count as matches, so abstentions cannot create a majority.
        votes = []
        for track in self.tracks:
            index = track.match(fix, heading)
            if index is not None:
                votes.append(track.vote(index, speed, self.threshold))
        if allow_cue and clock - self.last_cue >= COOLDOWN_SECONDS:
            for direction in (LEFT, RIGHT):
                if votes.count(direction) * 2 > len(votes):
                    self.last_cue = clock
                    return len(votes), direction
        return len(votes), 0


def sound_wav(direction, volume):
    rate = 44_100
    seconds = np.arange(round(rate * 0.15)) / rate
    phase = math.tau * 520 * seconds
    tone = (np.sin(phase) + 0.12 * np.sin(2 * phase)) / 1.12
    fade = 0.5 - 0.5 * np.cos(np.linspace(0, math.pi, round(rate * 0.03)))
    envelope = np.ones_like(tone)
    envelope[:len(fade)] = fade
    envelope[-len(fade):] = fade[::-1]
    pan = (1.0, 0.25) if direction == LEFT else (0.25, 1.0)
    frames = ((tone * envelope)[:, None] * pan * volume * 32767).astype("<i2")
    output = io.BytesIO()
    with wave.open(output, "wb") as wav:
        wav.setparams((2, 2, rate, 0, "NONE", "not compressed"))
        wav.writeframes(frames.tobytes())
    return output.getvalue()


def play_sound(wav):
    import winsound

    winsound.PlaySound(wav, winsound.SND_MEMORY | winsound.SND_NODEFAULT)


def finite_number(value):
    try:
        result = float(value)
    except (TypeError, ValueError, OverflowError):
        return None
    return result if not isinstance(value, bool) and math.isfinite(result) else None


def coordinates(lat, lon):
    lat, lon = finite_number(lat), finite_number(lon)
    if lat is not None and lon is not None and abs(lat) <= 90 and abs(lon) <= 180:
        return lat, lon
    return None


def parse_push(message):
    if not isinstance(message, dict) or not isinstance(message.get("payload"), list):
        raise ValueError("payload 배열이 필요합니다.")
    fixes = []
    for reading in message["payload"]:
        if not isinstance(reading, dict) or reading.get("name") != "location":
            continue
        values = reading.get("values")
        stamp = finite_number(reading.get("time"))
        if not isinstance(values, dict) or stamp is None or stamp < 0:
            continue
        point = coordinates(values.get("latitude"), values.get("longitude"))
        if point is None:
            continue
        speed = finite_number(values.get("speed"))
        bearing = finite_number(values.get("bearing"))
        fixes.append(Fix(
            stamp / 1e9, *point,
            speed if speed is not None and speed >= 0 else None,
            bearing if bearing is not None and 0 <= bearing <= 360 else None,
        ))
    return sorted(fixes, key=lambda fix: fix.timestamp)


class Recorder:
    def __init__(self, root, threshold, volume, quiet, audio):
        self.directory = root / "tracks"
        self.directory.mkdir(parents=True, exist_ok=True)
        self.predictor = Predictor([], threshold)
        self.sounds = {d: sound_wav(d, volume) for d in (LEFT, RIGHT)}
        self.quiet = quiet
        self.audio = audio
        self.playback = None
        self.file = self.writer = self.path = None
        self.last_received = None
        for path in sorted(self.directory.glob("*.csv")):
            self.learn(path)

    def learn(self, path):
        try:
            with path.open(newline="", encoding="utf-8") as file:
                points = [
                    point for row in csv.DictReader(file)
                    if (point := coordinates(row.get("lat"), row.get("lon"))) is not None
                ]
            if points:
                track = LearnedTrack.from_positions(*zip(*points))
                if track is not None:
                    self.predictor.tracks.append(track)
        except (OSError, UnicodeError, csv.Error) as exc:
            print(f"궤적 읽기 실패 ({path.name}): {exc}", file=sys.stderr)

    def log(self, message):
        if not self.quiet:
            print(message, flush=True)

    def start(self):
        stamp = datetime.now()
        while True:
            path = self.directory / f"{stamp:%Y%m%d_%H%M%S}.csv"
            try:
                file = path.open("x", newline="", encoding="utf-8")
                break
            except FileExistsError:
                stamp += timedelta(seconds=1)
        self.file, self.path = file, path
        self.writer = csv.writer(file)
        self.writer.writerow(("timestamp_s", "lat", "lon", "speed_mps", "bearing_deg"))
        self.log(f"기록 시작: {path.name}")

    def finish(self, learn=False):
        if self.file is not None:
            self.file.close()
            self.file = self.writer = None
            if learn:
                self.learn(self.path)
            self.log(f"기록 종료: {self.path.name} (과거 궤적 {len(self.predictor.tracks)}개)")
        self.last_received = None
        self.predictor.previous = None

    def expire(self, now):
        if self.last_received is not None and now - self.last_received >= IDLE_SECONDS:
            self.finish(learn=True)

    def receive(self, fixes, now):
        self.expire(now)
        accepted = 0
        for index, fix in enumerate(fixes):
            previous = self.predictor.previous
            if previous is not None and fix.timestamp <= previous.timestamp:
                continue
            if self.file is None:
                self.start()
            self.writer.writerow((fix.timestamp, fix.lat, fix.lon, fix.speed, fix.bearing))
            self.file.flush()
            accepted += 1
            self.last_received = now
            audio_ready = self.playback is None or self.playback.done()
            # Buffered fixes still inform position and heading. Only the latest can cue.
            _, cue = self.predictor.update(
                fix, cue_clock=now, allow_cue=index == len(fixes) - 1 and audio_ready,
            )
            if cue:
                self.log("커브 예고: " + ("왼쪽" if cue == LEFT else "오른쪽"))
                self.playback = self.audio.submit(self.play, cue)
        return accepted

    def play(self, direction):
        try:
            play_sound(self.sounds[direction])
        except (RuntimeError, ImportError) as exc:
            print(f"오디오 재생 실패: {exc}", file=sys.stderr)


class PushHandler(BaseHTTPRequestHandler):
    def setup(self):
        self.request.settimeout(3)
        super().setup()

    def do_POST(self):
        try:
            size = int(self.headers.get("Content-Length", ""))
            if not 0 < size <= 4 * 1024 * 1024:
                raise ValueError("POST 본문 크기가 올바르지 않습니다.")
            body = self.rfile.read(size)
            if len(body) != size:
                raise ValueError("POST 본문을 끝까지 받지 못했습니다.")
            fixes = parse_push(json.loads(body))
        except (ValueError, RecursionError, TimeoutError):
            self.reply(400, {"error": "Invalid Sensor Logger JSON or body"})
            return
        try:
            accepted = self.server.recorder.receive(fixes, time.monotonic())
        except OSError as exc:
            print(f"궤적 저장 실패: {exc}", file=sys.stderr)
            self.reply(500, {"error": "Could not save track"})
            return
        self.reply(200, {"accepted": accepted})

    def reply(self, status, message):
        body = json.dumps(message).encode("utf-8")
        try:
            self.send_response(status)
            self.send_header("Content-Type", "application/json")
            self.send_header("Content-Length", str(len(body)))
            self.end_headers()
            self.wfile.write(body)
        except (ConnectionError, TimeoutError):
            pass

    def log_message(self, format, *args):
        pass


class PushServer(HTTPServer):
    def server_bind(self):
        if sys.platform == "win32":
            # Windows SO_REUSEADDR can allow two listeners on the same port.
            self.allow_reuse_address = False
            self.socket.setsockopt(socket.SOL_SOCKET, socket.SO_EXCLUSIVEADDRUSE, 1)
        super().server_bind()

    def service_actions(self):
        self.recorder.expire(time.monotonic())


def lan_addresses():
    # Discover addresses from the local hostname without a remote route probe.
    addresses = set()
    try:
        addresses.update(socket.gethostbyname_ex(socket.gethostname())[2])
    except OSError:
        pass
    return sorted(ip for ip in addresses if not ip.startswith(("127.", "169.254.")))


def positive_number(value):
    number = finite_number(value)
    if number is None or number <= 0:
        raise argparse.ArgumentTypeError("양수여야 합니다.")
    return number


def volume_number(value):
    number = finite_number(value)
    if number is None or not 0 <= number <= 1:
        raise argparse.ArgumentTypeError("0~1 사이여야 합니다.")
    return number


def port_number(value):
    port = int(value)
    if not 1 <= port <= 65535:
        raise argparse.ArgumentTypeError("포트는 1~65535 사이여야 합니다.")
    return port


def main():
    parser = argparse.ArgumentParser(description="커브예고 RouteCue")
    parser.add_argument("--port", type=port_number, default=8765)
    parser.add_argument("--data-dir", type=Path,
                        default=Path(os.environ.get("LOCALAPPDATA") or Path.home() / "AppData/Local") / "RouteCue")
    parser.add_argument("--threshold", type=positive_number, default=DEFAULT_THRESHOLD)
    parser.add_argument("--volume", type=volume_number, default=DEFAULT_VOLUME)
    parser.add_argument("--quiet", action="store_true", help="실행 중 상태·예고 로그 숨김")
    parser.add_argument("--test-sound", choices=("left", "right"))
    args = parser.parse_args()
    if args.test_sound:
        try:
            direction = LEFT if args.test_sound == "left" else RIGHT
            play_sound(sound_wav(direction, args.volume))
        except (ImportError, RuntimeError) as exc:
            print(f"오디오 재생 실패: {exc}", file=sys.stderr)
            return 1
        return 0

    try:
        server = PushServer(("0.0.0.0", args.port), PushHandler)
    except OSError as exc:
        print(f"포트 {args.port}에서 수신을 시작할 수 없습니다. 사용 중인 포트인지 확인하거나 --port로 바꾸세요. ({exc})",
              file=sys.stderr)
        return 1
    try:
        with server, ThreadPoolExecutor(max_workers=1) as audio:
            server.recorder = Recorder(args.data_dir, args.threshold, args.volume, args.quiet, audio)
            addresses = lan_addresses()
            print(f"RouteCue 수신 대기 중 (0.0.0.0:{args.port})", flush=True)
            for ip in addresses:
                print(f"LAN IP {ip} | Sensor Logger URL http://{ip}:{args.port}/", flush=True)
            if not addresses:
                print(f"LAN IP를 찾지 못했습니다. ipconfig의 IPv4 주소를 http://<IPv4>:{args.port}/에 넣으세요.",
                      flush=True)
            print(f"저장 폴더: {server.recorder.directory}", flush=True)
            tracks = len(server.recorder.predictor.tracks)
            print(f"과거 궤적 {tracks}개" if tracks else "학습 중 (과거 궤적 없음)", flush=True)
            try:
                server.serve_forever()
            except KeyboardInterrupt:
                pass
            finally:
                server.recorder.finish()
    except OSError as exc:
        print(f"RouteCue 파일 또는 서버 오류: {exc}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
