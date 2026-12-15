"""Evaluate the live predictor against SIV2026 10 Hz drive recordings."""

import argparse
import csv
from dataclasses import dataclass
import math
from pathlib import Path
import runpy
import statistics
import time

import numpy as np

from route_cue import (
    DEFAULT_THRESHOLD, DEFAULT_VOLUME, LEFT, RIGHT, Fix, LearnedTrack, Predictor,
    play_sound, positive_number, sound_wav, volume_number,
)


ROOT = Path(__file__).resolve().parent.parent
DATA = ROOT / "data_siv2026"
DEFAULT_DRIVES = ("Golf_urban_1", "Golf_urban_2", "Golf_urban_3", "Passat_urban_1")


@dataclass
class Drive:
    timestamp: np.ndarray
    lat: np.ndarray
    lon: np.ndarray
    speed: np.ndarray

    @classmethod
    def read(cls, path):
        columns = ("t_s", "lat", "lon", "speed_kmh")
        with path.open(newline="", encoding="utf-8-sig") as file:
            values = np.array([
                [float(row[key]) for key in columns] for row in csv.DictReader(file)
            ])
        if len(values) < 10 or not np.isfinite(values).all():
            raise ValueError(f"1초 이상의 유효한 10 Hz 데이터가 필요합니다. ({path.name})")
        timestamp, lat, lon, speed = values.T
        if np.any(np.diff(timestamp) <= 0):
            raise ValueError(f"시간이 증가하는 데이터가 필요합니다. ({path.name})")
        return cls(timestamp - timestamp[0], lat, lon, speed / 3.6)

    def fixes(self):
        seconds = np.arange(int(self.timestamp[-1]) + 1)
        indices = np.searchsorted(self.timestamp, seconds, side="right") - 1
        for stamp, index in zip(seconds, indices):
            if stamp - self.timestamp[index] >= 1.0:
                continue
            speed = self.speed[index]
            yield Fix(float(stamp), float(self.lat[index]), float(self.lon[index]),
                      float(speed) if speed >= 0 else None)


@dataclass
class Result:
    events: int
    covered_events: int
    leads: list
    covered_leads: list
    wrong: int
    covered_wrong: int
    false_alarms: int
    covered_seconds: float
    seconds: float


def evaluate(drive, history, events, threshold, sounds):
    predictor = Predictor(history, threshold)
    cues = []
    seconds = drive.timestamp[-1] + 0.1
    matched = np.zeros(int(drive.timestamp[-1]) + 1, dtype=bool)
    for fix in drive.fixes():
        matches, cue = predictor.update(fix)
        matched[int(fix.timestamp)] = matches > 0
        if cue:
            cues.append((fix.timestamp, cue))
            if sounds is not None:
                play_sound(sounds[cue])

    covered_seconds = float(np.minimum(1.0, seconds - np.flatnonzero(matched)).sum())
    result = Result(len(events), 0, [], [], 0, 0, 0, covered_seconds, seconds)
    for onset, direction in events:
        # At the B-table checkpoint, only the most recent 1 Hz fix is available.
        covered = matched[max(0, math.floor(onset - 3))]
        result.covered_events += int(covered)
        for issued, cue_direction in cues:
            lead = onset - issued
            if 0.5 - 1e-8 <= lead <= 5.0 + 1e-8:
                result.leads.append(lead)
                result.wrong += cue_direction != direction
                if covered:
                    result.covered_leads.append(lead)
                    result.covered_wrong += cue_direction != direction
                break
    # B accepts alerts from 5 seconds before until 1 second after onset for
    # false-alarm counting. A late alert still does not earn a hit.
    result.false_alarms = sum(
        not any(-1.0 - 1e-8 <= onset - issued <= 5.0 + 1e-8 for onset, _ in events)
        for issued, _ in cues
    )
    return result


def combine(results):
    return Result(
        sum(r.events for r in results),
        sum(r.covered_events for r in results),
        [lead for r in results for lead in r.leads],
        [lead for r in results for lead in r.covered_leads],
        sum(r.wrong for r in results),
        sum(r.covered_wrong for r in results),
        sum(r.false_alarms for r in results),
        sum(r.covered_seconds for r in results),
        sum(r.seconds for r in results),
    )


def metrics(events, leads, wrong, false_alarms, seconds):
    hits = len(leads)
    hit_rate = f"{hits / events:.1%}" if events else "—"
    false_rate = f"{60 * false_alarms / seconds:.2f}" if seconds else "—"
    median = f"{statistics.median(leads):.1f}초" if leads else "—"
    return (f"사건 {events} | 적중 {hits} ({hit_rate}) | 방향 오류 {wrong}/{hits} | "
            f"오경보 {false_alarms}건 ({false_rate}/분) | 선행 중앙값 {median}")


def show(name, result):
    coverage = result.covered_seconds / result.seconds
    print(f"{name} | 메모리 일치 범위 {coverage:.1%}")
    print("  전체 주행  " + metrics(result.events, result.leads, result.wrong,
                                     result.false_alarms, result.seconds))
    print("  B표 비교   " + metrics(result.covered_events, result.covered_leads,
                                     result.covered_wrong, result.false_alarms,
                                     result.covered_seconds))


def resolve_drive(name):
    path = Path(name)
    if path.is_file():
        return path.resolve()
    for candidate in DATA.glob("*_10hz.csv"):
        if name in (candidate.name, candidate.stem, candidate.stem.removeprefix("VW_").removesuffix("_10hz")):
            return candidate.resolve()
    raise ValueError(f"주행 파일을 찾지 못했습니다. ({name})")


def main():
    parser = argparse.ArgumentParser(description="SIV2026 주행 커브 예고 검증")
    parser.add_argument("target", nargs="?", help="대상 주행 이름 또는 CSV 경로")
    parser.add_argument("memory", nargs="*", help="별개 과거 주행 이름 또는 CSV 경로")
    parser.add_argument("--all", action="store_true", help="겹치는 네 주행의 교차 검증")
    parser.add_argument("--threshold", type=positive_number, default=DEFAULT_THRESHOLD)
    parser.add_argument("--sound", action="store_true")
    parser.add_argument("--volume", type=volume_number, default=DEFAULT_VOLUME)
    args = parser.parse_args()
    if (args.all and args.target) or (not args.all and not args.memory):
        parser.error("--all 또는 대상 주행과 하나 이상의 과거 주행을 지정하세요.")

    started = time.perf_counter()
    try:
        if args.all:
            paths = [resolve_drive(name) for name in DEFAULT_DRIVES]
            targets, memories = paths, paths
        else:
            targets = [resolve_drive(args.target)]
            memories = list(dict.fromkeys(resolve_drive(name) for name in args.memory))
            if targets[0] in memories:
                raise ValueError("대상 주행을 과거 메모리에도 넣을 수 없습니다.")

        drives = {path: Drive.read(path) for path in dict.fromkeys(targets + memories)}
        tracks = {
            path: LearnedTrack.from_positions(drives[path].lat, drives[path].lon, smoothing=9)
            for path in memories
        }
        source = runpy.run_path(str(ROOT / "53_claude_cue_timing_model.py"))
        sounds = {d: sound_wav(d, args.volume) for d in (LEFT, RIGHT)} if args.sound else None
        results = []
        for path in targets:
            history = [track for reference, track in tracks.items()
                       if reference != path and track is not None]
            # Method 53 supplies offline labels. The predictor receives none of them.
            axes = source["load_drive"](path)
            events = [
                (drives[path].timestamp[start], direction)
                for axis, start, _, direction, _ in source["events"](
                    axes, thr=np.nextafter(args.threshold, -np.inf),
                )
                if axis == 1
            ]
            result = evaluate(drives[path], history, events, args.threshold, sounds)
            show(path.stem, result)
            results.append(result)
        if args.all:
            show("합계", combine(results))
        print(f"실행 시간 {time.perf_counter() - started:.2f}초")
    except (OSError, ValueError, KeyError, ImportError, RuntimeError) as exc:
        parser.exit(1, f"리플레이 오류: {exc}\n")


if __name__ == "__main__":
    main()
