// What-if: two copies of the factory start from the same minute, one with things switched off, and
// both run ahead. The simulation is seeded, so the only difference between them is what was switched.
// The live factory is never touched.
'use strict';

const { createCell, SHIFT_END } = require('./machines');

const PACE = 2; // Units an assembly cell builds in a minute at its target cycle.

const whole = (value, low, high) => Math.min(high, Math.max(low, Math.round(Number(value)) || low));
const indexes = (list, count) =>
  Array.from(new Set(Array.isArray(list) ? list : [])).filter(i => Number.isInteger(i) && i >= 0 && i < count);
const round = value => Number(value.toFixed(1));
const mean = list => (list.length ? list.reduce((a, b) => a + b, 0) / list.length : 0);
const sum = (list, pick) => list.reduce((total, item) => total + pick(item), 0);

// OEE and its three shares over the minutes run, averaged over the 8 CNC machines and 4 cells.
function effectiveness(start, end, minutes) {
  const units = [];
  const add = (before, after, pace) => {
    const run = after.runMinutes - before.runMinutes;
    const good = after.good - before.good;
    const made = good + after.rejected - before.rejected;
    units.push({
      oee: Math.min(1, good / (minutes * pace)),
      availability: Math.min(1, run / minutes),
      performance: run > 0 ? Math.min(1, made / (run * pace)) : null,
      quality: made > 0 ? good / made : null
    });
  };
  end.machines.forEach((m, i) => add(start.machines[i], m, (4 + m.cycleMinutes) / m.cycleMinutes));
  end.assembly.cells.forEach((c, i) => add(start.assembly.cells[i], c, PACE));
  const share = key => round(100 * mean(units.map(u => u[key]).filter(v => v !== null)));
  return {
    oee: share('oee'), availability: share('availability'),
    performance: share('performance'), quality: share('quality')
  };
}

function figures(start, frames) {
  const end = frames[frames.length - 1];
  const gained = pick => pick(end) - pick(start);
  return {
    ...effectiveness(start, end, frames.length),
    units: gained(f => sum(f.assembly.cells, c => c.good)),
    inspected: gained(f => f.quality.inspected),
    packed: gained(f => sum(f.packaging.tables, t => t.cartons)),
    loaded: gained(f => f.dispatch.loaded),
    parts: end.assembly.stock,
    power: Math.round(mean(frames.map(f => f.utilities.power)))
  };
}

// The first minute, counted from the start, at which the scenario is worse than no change.
function firstMinute(what, base, count) {
  const at = what.findIndex((frame, i) => count(frame) > count(base[i]));
  return at < 0 ? -1 : at + 1;
}

function events(what, base) {
  const waiting = f => f.assembly.cells.filter(c => c.state === 'WAITING' && c.alarm.startsWith('No CNC')).length;
  const airless = f => f.assembly.cells.filter(c => c.state === 'STOPPED' && c.alarm.startsWith('Low vacuum')).length;
  return [
    [firstMinute(what, base, airless), 'Assembly grippers stop, air pressure too low'],
    [firstMinute(what, base, waiting), 'Assembly waits for CNC parts'],
    [firstMinute(what, base, f => (f.quality.deskState === 'WAITING' ? 1 : 0)), 'Inspection runs out of units'],
    [firstMinute(what, base, f => f.packaging.tables.filter(t => t.state !== 'RUNNING').length),
      'A packing table has nothing to pack']
  ].filter(([minute]) => minute > 0)
    .sort((a, b) => a[0] - b[0])
    .map(([minute, text]) => `+${minute} min  ${text}`);
}

// request: { id, from, minutes, machines: [index], cells: [index], compressor: bool }
function runScenario(request) {
  const off = {
    machines: indexes(request.machines, 8),
    cells: indexes(request.cells, 4),
    compressor: request.compressor === true
  };
  const base = createCell();
  const what = createCell();
  const from = whole(request.from, base.minute(), SHIFT_END);
  // Zero minutes asks for "to the end of the shift".
  const minutes = whole(request.minutes || SHIFT_END - from, 1, 480);
  while (base.minute() < from) {
    base.advance();
    what.advance();
  }

  const start = base.latest();
  what.switchOff(off);
  const baseFrames = [];
  const whatFrames = [];
  for (let i = 0; i < minutes; i++) {
    baseFrames.push(base.advance());
    whatFrames.push(what.advance());
  }

  const end = whatFrames[minutes - 1];
  const usual = baseFrames[minutes - 1];
  // A unit counts as affected only where it would otherwise have been running.
  const unit = (switched, now, then) => (switched ? 'OFF'
    : now.state !== 'RUNNING' && then.state === 'RUNNING' ? 'WAITING' : 'OK');
  return {
    type: 'whatif',
    whatif: {
      id: whole(request.id, 0, 1e9), from, minutes,
      base: figures(start, baseFrames),
      what: figures(start, whatFrames),
      machines: end.machines.map((m, i) => unit(off.machines.includes(i), m, usual.machines[i])),
      cells: end.assembly.cells.map((c, i) => unit(off.cells.includes(i), c, usual.assembly.cells[i])),
      events: events(whatFrames, baseFrames)
    }
  };
}

module.exports = { runScenario };
