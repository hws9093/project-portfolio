import test from 'node:test';
import assert from 'node:assert/strict';
import {courseDistanceProgress} from './course-distance.ts';
import {crewTrackLayout} from './crew-track-layout.ts';

test('거리 기준에 이르러도 통과 확인 전에는 완주로 표시하지 않는다', () => {
  assert.equal(courseDistanceProgress(5, 5000, false)?.percent, 99);
  assert.equal(courseDistanceProgress(5, 5000, true)?.percent, 100);
});

test('유효하지 않은 목표와 측정값은 진행률로 표시하지 않는다', () => {
  assert.equal(courseDistanceProgress(0, 100, false), null);
  assert.equal(courseDistanceProgress(5, -1, false), null);
  assert.equal(courseDistanceProgress(5, NaN, false), null);
});

test('같은 거리를 달린 사람은 가로 위치를 유지하고 다른 줄에 배치한다', () => {
  const {items} = crewTrackLayout([{id: 'a', km: 2}, {id: 'b', km: 2}], 400);
  assert.equal(items[0].x, items[1].x);
  assert.notEqual(items[0].row, items[1].row);
});
