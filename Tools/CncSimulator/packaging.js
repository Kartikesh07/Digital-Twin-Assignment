// Packaging: units that passed inspection are packed into cartons at four tables, carried down two
// roller conveyors and built into pallets that two stretch wrappers wrap.
'use strict';

const SHIFT_START = 14 * 60;
const CAPACITY = 8;
const UNITS_PER_CARTON = 4;
const TABLE_RATE = 2.6;
const PALLET_CARTONS = 12;
const PALLET_TARGET = 75;
const CARTON_WEIGHT = 12.4;
const FILM_PER_PALLET = 4;

// Example limits for the simulation. Conveyor motor current in amps, film in percent of a roll.
const LIMITS = { currentWarning: 2.6, currentFault: 3.4, filmWarning: 15, stockWarning: 20 };

function createPackaging(random) {
  const noise = amount => (random() * 2 - 1) * amount;
  const round = (value, places = 1) => Number(value.toFixed(places));
  let p;

  function set(station, minute, state, reason) {
    if (station.state !== state || station.reason !== reason) Object.assign(station, { state, reason, since: minute });
  }

  function stepLine(line, minute) {
    if (line.clearing > 0 && --line.clearing === 0) Object.assign(line, { rise: 0, current: 1.8, maintenance: '' });
    if (line.clearing > 0) return Object.assign(line, { speed: 0, current: 0, onLine: line.stuck });

    set(line, minute, 'RUNNING', '');
    line.current = line.rise > 0 ? line.current + line.rise : 1.8 + noise(0.12);
    line.speed = 0.3 + noise(0.01);
    if (line.current >= LIMITS.currentFault) {
      line.jams++;
      line.clearing = 8;
      line.stuck = line.onLine;
      set(line, minute, 'STOPPED', `Jam, motor at ${line.current.toFixed(1)} A`);
    } else if (line.current >= LIMITS.currentWarning) {
      line.maintenance = `motor current ${line.current.toFixed(1)} A`;
    }
  }

  function stepTable(table, line, minute, available) {
    table.output = 0;
    if (table.restockIn > 0 && --table.restockIn === 0) table.stock = 100;
    if (table.stock < LIMITS.stockWarning && table.restockIn === 0) table.restockIn = 5;

    if (line.state !== 'RUNNING') {
      set(table, minute, 'WAITING', 'Conveyor stopped');
    } else if (table.stock <= 0) {
      set(table, minute, 'WAITING', 'Out of cartons');
    } else if (available < 0.5) {
      set(table, minute, 'WAITING', 'Nothing to pack');
    } else {
      set(table, minute, 'RUNNING', '');
    }
    if (table.state !== 'RUNNING') {
      table.packSeconds = 0;
      return 0;
    }

    table.runMinutes++;
    const units = Math.min(available, TABLE_RATE + noise(0.15));
    table.output = units;
    table.packSeconds = 60 * UNITS_PER_CARTON / TABLE_RATE + noise(4);
    table.partial += units / UNITS_PER_CARTON;
    while (table.partial >= 1 && table.stock > 0) {
      table.partial -= 1;
      table.stock--;
      // Every carton is weighed; a light one has something missing and goes back.
      const missing = random() < 0.012;
      table.weight = CARTON_WEIGHT + noise(0.05) - (missing ? 0.9 : 0);
      table.lastResult = missing ? 'UNDERWEIGHT' : 'OK';
      if (missing) {
        table.rejected++;
      } else {
        table.cartons++;
        line.cartons++;
        line.pending++;
      }
    }
    return units;
  }

  function stepWrapper(wrapper, line, minute) {
    if (wrapper.changeIn > 0 && --wrapper.changeIn === 0) wrapper.film = 100;
    if (wrapper.wrapping > 0) {
      if (--wrapper.wrapping === 0) {
        wrapper.pallets++;
        p.pallets++;
        wrapper.film = Math.max(0, wrapper.film - FILM_PER_PALLET);
      }
    } else if (wrapper.onPallet >= PALLET_CARTONS && wrapper.film > 0) {
      wrapper.onPallet -= PALLET_CARTONS;
      wrapper.wrapping = 2;
    }

    // Cartons arrive from the line whether or not the wrapper can start on them.
    const arriving = line.state === 'RUNNING' ? line.pending : 0;
    wrapper.onPallet += arriving;
    line.pending -= arriving;
    if (line.state === 'RUNNING') line.onLine = arriving + 1;

    if (wrapper.film <= 0) {
      if (wrapper.changeIn === 0) wrapper.changeIn = 9;
      set(wrapper, minute, 'WAITING', 'Out of stretch film');
    } else if (wrapper.wrapping > 0) {
      set(wrapper, minute, 'RUNNING', '');
    } else {
      set(wrapper, minute, 'IDLE', 'Building the next pallet');
    }
    wrapper.tension = wrapper.state === 'RUNNING' ? 9 + noise(0.6) : 0;
  }

  const stationBase = () => ({ state: 'RUNNING', reason: '', since: SHIFT_START });

  return {
    palletsWrapped: () => p.pallets,

    restart() {
      p = {
        occupancy: 4, entries: new Array(8).fill(0), queue: 12, passed: 0, pallets: 0,
        tables: [90, 70, 45, 80].map(stock => ({
          ...stationBase(), cartons: 0, rejected: 0, partial: 0, output: 0, runMinutes: 0, packSeconds: 0,
          weight: CARTON_WEIGHT, lastResult: 'OK', stock, restockIn: 0
        })),
        lines: [0, 1].map(() => ({
          ...stationBase(), speed: 0.3, current: 1.8, rise: 0, clearing: 0, stuck: 0, onLine: 1,
          pending: 0, cartons: 0, jams: 0, maintenance: ''
        })),
        wrappers: [96, 72].map(film => ({
          ...stationBase(), state: 'IDLE', onPallet: 0, wrapping: 0, film, changeIn: 0, pallets: 0, tension: 0
        }))
      };
    },

    // "passed" is the number of units that have passed inspection so far.
    step(minute, openingMinute, passed) {
      p.queue += passed - p.passed;
      p.passed = passed;

      if (minute === openingMinute + 2) p.lines[0].rise = 0.2;
      if (minute === openingMinute - 4) p.wrappers[1].film = 8;

      p.lines.forEach(line => stepLine(line, minute));

      const working = p.tables.filter((table, i) => p.lines[i >> 1].state === 'RUNNING' && table.stock > 0);
      const share = working.length ? p.queue / working.length : 0;
      p.tables.forEach((table, i) => {
        p.queue -= stepTable(table, p.lines[i >> 1], minute, Math.min(share, p.queue));
      });
      p.wrappers.forEach((wrapper, i) => stepWrapper(wrapper, p.lines[i], minute));

      if (random() < 0.08) {
        const enter = p.occupancy <= 3 || (p.occupancy < CAPACITY && random() < 0.5);
        p.occupancy += enter ? 1 : -1;
        const hour = Math.floor((minute - SHIFT_START) / 60);
        if (enter && hour < p.entries.length) p.entries[hour]++;
      }
    },

    snapshot() {
      return {
        occupancy: p.occupancy, entries: p.entries.slice(), queue: Math.max(0, Math.round(p.queue)),
        pallets: p.pallets, palletTarget: PALLET_TARGET, palletCartons: PALLET_CARTONS,
        tables: p.tables.map(t => ({
          state: t.state, reason: t.reason, since: t.since, cartons: t.cartons, rejected: t.rejected,
          output: round(t.output, 3), packSeconds: Math.round(t.packSeconds), weight: round(t.weight, 2),
          expectedWeight: CARTON_WEIGHT, lastResult: t.lastResult, stock: t.stock
        })),
        lines: p.lines.map(l => ({
          state: l.state, reason: l.reason, since: l.since, speed: round(l.speed, 2), current: round(l.current, 2),
          onLine: l.onLine, cartons: l.cartons, jams: l.jams, maintenance: l.maintenance
        })),
        wrappers: p.wrappers.map(w => ({
          state: w.state, reason: w.reason, since: w.since, onPallet: Math.min(w.onPallet, PALLET_CARTONS),
          tension: round(w.tension), film: Math.round(w.film), pallets: w.pallets
        }))
      };
    }
  };
}

module.exports = { createPackaging };
