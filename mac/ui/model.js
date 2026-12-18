(() => {
  'use strict';

  // The UI passes local calendar dates. UTC arithmetic on their components
  // avoids a 23- or 25-hour day changing the result of a calendar calculation.
  function calendarDate(day) {
    const date = new Date(day + 'T00:00:00Z');
    if (typeof day !== 'string' || !Number.isFinite(date.getTime()) ||
        date.toISOString().slice(0, 10) !== day) {
      throw new RangeError('Некорректная дата');
    }
    return date;
  }

  function shift(day, offset) {
    const date = calendarDate(day);
    date.setUTCDate(date.getUTCDate() + offset);
    return date.toISOString().slice(0, 10);
  }

  function copyItem({ id, text, day, important }) {
    calendarDate(day);
    if (typeof id !== 'string' || !id || typeof text !== 'string' || !text.trim()) {
      throw new TypeError('Проверьте текст и номер дела');
    }
    return { id, text, day, important: !!important };
  }

  function copyReport(report) {
    if (!report) return null;
    const { start, end, done, open } = report;
    if (calendarDate(end).getUTCDay() !== 5 || shift(end, -4) !== start ||
        !Number.isSafeInteger(done) || done < 0 || !Number.isSafeInteger(open) || open < 0) {
      throw new TypeError('Не удалось прочитать сводку');
    }
    return { start, end, done, open };
  }

  class Planner {
    constructor(state, today) {
      // Avoid private-method syntax unsupported by the WebKit shipped with Big Sur.
      this._pending = new WeakSet();
      if (state == null) state = {};
      if (typeof state !== 'object' || Array.isArray(state) ||
          ('items' in state && !Array.isArray(state.items))) {
        throw new TypeError('Не удалось прочитать список дел');
      }
      this.items = (state.items || []).map(copyItem);
      if (new Set(this.items.map(item => item.id)).size !== this.items.length) {
        throw new TypeError('Повторяется номер дела');
      }
      this.firstDay = state.firstDay == null ? today : state.firstDay;
      this.dismissedFriday = state.dismissedFriday == null ? null : state.dismissedFriday;
      calendarDate(this.firstDay);
      if (this.dismissedFriday !== null) calendarDate(this.dismissedFriday);
      this.fridayReport = copyReport(state.fridayReport);
      this.counts = {};
      for (const [day, count] of Object.entries(state.counts || {})) {
        calendarDate(day);
        if (!Number.isSafeInteger(count) || count < 0) throw new TypeError('Неверное число дел');
        if (count) this.counts[day] = count;
      }
      this.tick(today);
    }

    tick(today) {
      const weekday = calendarDate(today).getUTCDay();
      this.today = today;
      this.friday = shift(today, -((weekday + 2) % 7));
      // Capture a missed Friday before pruning the counters or changing open tasks.
      if (today === this.friday) {
        this.fridayReport = null;
      } else if (this.friday >= this.firstDay && (!this.fridayReport || this.fridayReport.end !== this.friday)) {
        this.fridayReport = this._summary(shift(this.friday, -4), this.friday);
      }
      const earliest = shift(today, -6);
      for (const day of Object.keys(this.counts)) {
        if (day < earliest) delete this.counts[day];
      }
    }

    add(text, day, important = false) {
      if (typeof text !== 'string' || !text.trim()) throw new TypeError('Введите текст дела');
      calendarDate(day);
      const id = typeof crypto !== 'undefined' && crypto.randomUUID ? crypto.randomUUID() :
        Date.now().toString(36) + '-' + Math.random().toString(36).slice(2);
      const item = { id, text: text.trim(), day, important: !!important };
      this.items.push(item);
      return item;
    }

    remove(item, done) {
      const index = this.items.indexOf(item);
      if (index < 0) return null;
      const transaction = { item, index, day: this.today, done: !!done };
      this.items.splice(index, 1);
      if (done) this.counts[this.today] = this.done(this.today) + 1;
      this._pending.add(transaction);
      return transaction;
    }

    undo(transaction) {
      if (!this._pending.delete(transaction)) return;
      const { item, index, day, done } = transaction;
      this.items.splice(index, 0, item);
      if (done && this.counts[day] && --this.counts[day] === 0) delete this.counts[day];
      // A click just before midnight can be undone on Saturday.
      if (this.fridayReport && this.fridayReport.end === day) {
        if (item.day <= day) this.fridayReport.open++;
        if (done) this.fridayReport.done--;
      }
    }

    due(day) {
      return this.items.filter(item => item.day <= day).length;
    }

    done(day) {
      return this.counts[day] || 0;
    }

    _summary(start, end) {
      let done = 0;
      for (const [day, count] of Object.entries(this.counts)) {
        if (day >= start && day <= end) done += count;
      }
      return { start, end, done, open: this.due(end) };
    }

    week() {
      const weekday = calendarDate(this.today).getUTCDay();
      if (this.firstDay > this.friday && weekday >= 1 && weekday <= 4) {
        return this._summary(shift(this.today, 1 - weekday), this.today);
      }
      if (this.fridayReport && this.fridayReport.end === this.friday) return { ...this.fridayReport };
      return this._summary(shift(this.friday, -4), this.friday);
    }

    showWeek() {
      if (this.firstDay > this.friday || (this.dismissedFriday && this.dismissedFriday >= this.friday)) {
        return false;
      }
      if (this.firstDay !== this.friday) return true;
      const report = this.week();
      return report.done > 0 || report.open > 0;
    }

    dismissWeek() {
      this.dismissedFriday = this.friday;
    }

    serialize() {
      return {
        items: this.items.map(copyItem),
        firstDay: this.firstDay,
        dismissedFriday: this.dismissedFriday,
        counts: { ...this.counts },
        fridayReport: copyReport(this.fridayReport)
      };
    }
  }

  (typeof window !== 'undefined' ? window : globalThis).Planner = Planner;
})();
