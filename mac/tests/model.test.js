'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
require('../ui/model.js');
const { Planner } = globalThis;

const monday = '2026-12-14';
const thursday = '2026-12-17';
const friday = '2026-12-18';
const saturday = '2026-12-19';
const sunday = '2026-12-20';
const nextMonday = '2026-12-21';
const nextFriday = '2026-12-25';

function restart(planner, date) {
  return new Planner(JSON.parse(JSON.stringify(planner.serialize())), date);
}

test('empty first Friday, future plans, live report, dismissal and next Friday', () => {
  const p = new Planner(null, friday);
  assert.equal(p.showWeek(), false);
  p.add('Суббота', saturday);
  assert.equal(p.showWeek(), false);
  const now = p.add('Пятница', friday);
  assert.equal(p.showWeek(), true);
  assert.deepEqual(p.week(), { start: monday, end: friday, done: 0, open: 1 });
  p.remove(now, true);
  assert.deepEqual(p.week(), { start: monday, end: friday, done: 1, open: 0 });
  p.dismissWeek();
  const q = restart(p, friday);
  assert.equal(q.showWeek(), false);
  q.tick(nextFriday);
  assert.equal(q.showWeek(), true);
  assert.deepEqual(q.week(), { start: nextMonday, end: nextFriday, done: 0, open: 1 });
});

test('first installation on a weekend or weekday does not announce a prior week', () => {
  for (const date of [saturday, sunday, nextMonday, '2026-12-22', '2026-12-23', '2026-12-24']) {
    const p = new Planner({}, date);
    p.add('Новое дело', date);
    assert.equal(p.showWeek(), false);
    assert.deepEqual(p.week(), date < nextMonday
      ? { start: monday, end: friday, done: 0, open: 0 }
      : { start: nextMonday, end: date, done: 0, open: 1 });
    p.tick(nextFriday);
    assert.equal(p.showWeek(), true);
  }
});

test('text, priority and due dates survive a JSON round trip without shared references', () => {
  const p = new Planner(null, thursday);
  const a = p.add('  Встреча <&> 🐱  ', monday, true);
  const b = p.add('Дело', thursday);
  const c = p.add('Дело', friday);
  assert.equal(a.text, 'Встреча <&> 🐱');
  assert.equal(a.important, true);
  assert.notEqual(b.id, c.id);
  assert.equal(p.due(thursday), 2);
  assert.equal(p.due(friday), 3);
  b.text = 'Исправлено';
  b.important = true;
  const state = p.serialize();
  const q = new Planner(state, thursday);
  assert.deepEqual(q.items, p.items);
  b.text = 'Изменено позже';
  state.items[0].text = 'Новая строка';
  assert.equal(q.items[1].text, 'Исправлено');
  assert.equal(q.items[0].text, 'Встреча <&> 🐱');
});

test('completing and deleting are different, undo restores order exactly once', () => {
  const p = new Planner(null, friday);
  const first = p.add('Первое', monday);
  const second = p.add('Второе', friday);
  const last = p.add('Третье', saturday);
  const removed = p.remove(second, false);
  assert.equal(p.done(friday), 0);
  assert.equal(p.remove(second, true), null);
  p.undo(removed);
  p.undo(removed);
  assert.deepEqual(p.items, [first, second, last]);
  const completed = p.remove(second, true);
  assert.equal(p.done(friday), 1);
  assert.equal(p.remove(second, true), null);
  assert.equal(p.done(friday), 1);
  assert.ok(!JSON.stringify(p.serialize()).includes(second.text));
  p.undo(completed);
  p.undo(completed);
  assert.deepEqual(p.items, [first, second, last]);
  assert.equal(p.done(friday), 0);
});

test('undo after midnight corrects the frozen Friday report only for Friday changes', () => {
  for (const done of [true, false]) {
    const p = new Planner(null, thursday);
    const item = p.add('Вернуть', thursday);
    p.tick(friday);
    const transaction = p.remove(item, done);
    p.tick(saturday);
    assert.equal(p.week().done, Number(done));
    p.undo(transaction);
    assert.deepEqual(p.week(), { start: monday, end: friday, done: 0, open: 1 });
    p.undo(p.remove(item, done));
    assert.deepEqual(p.week(), { start: monday, end: friday, done: 0, open: 1 });
    assert.equal(p.done(saturday), 0);
  }
});

test('weekends count towards daily progress but not Monday to Friday totals', () => {
  const p = new Planner(null, '2026-12-13');
  p.remove(p.add('Воскресенье', '2026-12-13'), true);
  p.tick(monday);
  p.remove(p.add('Понедельник', monday), true);
  const old = p.add('Давно пора', '2026-11-02');
  p.add('Будущее', saturday);
  p.tick(friday);
  const report = { start: monday, end: friday, done: 1, open: 1 };
  assert.deepEqual(p.week(), report);
  p.tick(saturday);
  p.remove(old, true);
  assert.equal(p.done(saturday), 1);
  assert.deepEqual(p.week(), report);
  const q = restart(p, nextMonday);
  assert.deepEqual(q.week(), report);
  q.tick(nextFriday);
  assert.deepEqual(q.week(), { start: nextMonday, end: nextFriday, done: 0, open: 1 });
});

test('a missed Friday is calculated before pruning, older weeks are replaced', () => {
  const p = new Planner(null, monday);
  p.remove(p.add('Уже готово', monday), true);
  p.add('К пятнице', friday);
  p.add('На завтра', saturday);
  const q = restart(p, '2026-12-24');
  assert.equal(q.showWeek(), true);
  assert.deepEqual(q.week(), { start: monday, end: friday, done: 1, open: 1 });
  assert.deepEqual(q.serialize().counts, {});
  q.dismissWeek();
  assert.equal(restart(q, '2026-12-24').showWeek(), false);
  q.tick('2027-01-06');
  assert.equal(q.showWeek(), true);
  assert.deepEqual(q.week(), { start: '2026-12-28', end: '2027-01-01', done: 0, open: 2 });
});

test('local dates cross leap day and the daylight saving weekend unchanged', () => {
  const p = new Planner(null, '2024-02-29');
  p.remove(p.add('29 февраля', '2024-02-29'), true);
  p.tick('2024-03-01');
  assert.deepEqual(p.week(), { start: '2024-02-26', end: '2024-03-01', done: 1, open: 0 });
  p.tick('2024-03-11');
  assert.deepEqual(p.week(), { start: '2024-03-04', end: '2024-03-08', done: 0, open: 0 });
});

test('invalid input cannot add an empty item or a nonexistent day', () => {
  const p = new Planner(null, monday);
  assert.throws(() => p.add(' \t ', monday), TypeError);
  assert.throws(() => p.add('Ошибочная дата', '2026-02-29'), RangeError);
  assert.throws(() => p.tick('2026-02-30'), RangeError);
  assert.equal(p.items.length, 0);
  assert.throws(() => new Planner({ items: null }, monday), TypeError);
  assert.throws(() => new Planner({ counts: { [monday]: -1 } }, monday), TypeError);
  const item = p.add('Дело', monday);
  assert.throws(() => new Planner({ items: [item, item] }, monday), TypeError);
});
