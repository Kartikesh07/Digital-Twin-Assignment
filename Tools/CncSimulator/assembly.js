// The four robotic assembly cells. They build units from the parts the CNC cell machines, taken
// from a stock buffer between the two, so a CNC shortfall eventually leaves the robots waiting.
'use strict';

const SHIFT_START = 14 * 60;
const CAPACITY = 8;
const PARTS_PER_UNIT = 2;
const TARGET_CYCLE = 30;
const STOCK_CAPACITY = 160;
const STOCK_WARNING = 40;
// A cell that ran out waits for this many parts, so it does not stop and start every minute.
const STOCK_RESTART = 30;
const SERVICE_HOURS = 250;

// Example limits for the simulation. Vacuum is how far below atmosphere the gripper pulls, in kPa.
const LIMITS = { vacuumWarning: 55, vacuumFault: 45, motorWarning: 70, feederWarning: 15 };

const PROGRAMS = ['Gearbox sub-assembly', 'Pump assembly', 'Bearing press-fit', 'Valve assembly'];

function createAssembly(random) {
  const noise = amount => (random() * 2 - 1) * amount;
  const round = (value, places = 1) => Number(value.toFixed(places));
  const state = {};

  function createCell(i) {
    return {
      state: 'RUNNING', reason: '', since: SHIFT_START, remaining: 0, maintenance: '',
      program: PROGRAMS[i], good: 0, rejected: 0, screwPass: 0, screwFail: 0, runMinutes: 0, energy: 0,
      partial: 0, output: 0, cycleTime: 0, speedOverride: 100, toolSpeed: 0, payload: 0,
      loads: [0, 0, 0, 0, 0, 0], motors: [34, 34, 34, 34, 34, 34],
      vacuum: 70, vacuumLeak: 0, pickSuccess: 100, power: 0,
      feeder: 96 - i * 14, feederRefillIn: 0, feederLate: 0,
      serviceIn: 190 - i * 37
    };
  }

  function stop(cell, minute, status, reason, minutes) {
    Object.assign(cell, { state: status, reason, since: minute, remaining: minutes });
    Object.assign(cell, { toolSpeed: 0, payload: 0, cycleTime: 0, loads: [0, 0, 0, 0, 0, 0] });
    cell.power = status === 'WAITING' ? 0.9 : 0.4;
  }

  function resume(cell, minute) {
    if (cell.state === 'STOPPED' && cell.vacuumLeak > 0) {
      Object.assign(cell, { vacuum: 70, vacuumLeak: 0, maintenance: '' });
    }
    Object.assign(cell, { state: 'RUNNING', reason: '', since: minute });
  }

  function feeder(cell, minute) {
    if (cell.feederRefillIn > 0 && --cell.feederRefillIn === 0) cell.feeder = 100;
    if (cell.state === 'RUNNING') cell.feeder = Math.max(0, cell.feeder - 0.75 - random() * 0.2);
    // An operator tops the feeder up when it runs low; "feederLate" delays one of them.
    if (cell.feeder < 25 && cell.feederRefillIn === 0) {
      cell.feederRefillIn = cell.feederLate || 4;
      cell.feederLate = 0;
    }
  }

  function work(cell, parts) {
    cell.runMinutes++;
    cell.cycleTime = TARGET_CYCLE + 0.5 + noise(1.2) + (100 - cell.pickSuccess) * 0.5;
    cell.toolSpeed = 850 * cell.speedOverride / 100 + noise(60);
    cell.payload = 2.4 + noise(0.5);
    cell.loads = [38, 52, 44, 21, 27, 15].map(load => load + noise(7));
    cell.power = 4.2 + noise(0.6);

    const units = Math.min(60 / cell.cycleTime, parts / PARTS_PER_UNIT);
    cell.partial += units;
    cell.output = units;
    const finished = Math.floor(cell.partial);
    cell.partial -= finished;
    for (let i = 0; i < finished; i++) {
      // A weak grip misplaces parts, so rejects rise as the vacuum falls.
      const reject = random() < 0.008 + (100 - cell.pickSuccess) * 0.004;
      if (reject) cell.rejected++;
      else cell.good++;
      for (let screw = 0; screw < 4; screw++) {
        if (random() < 0.003) cell.screwFail++;
        else cell.screwPass++;
      }
    }
    return units * PARTS_PER_UNIT;
  }

  function stepCell(cell, minute, stock) {
    cell.output = 0;
    if (cell.state !== 'RUNNING' && cell.remaining > 0 && --cell.remaining === 0) {
      // With the air still gone there is nothing to restart into.
      const airless = cell.reason.startsWith('Low vacuum') && 70 - state.vacuumLoss <= LIMITS.vacuumFault;
      if (airless) cell.remaining = 1;
      else resume(cell, minute);
    }
    feeder(cell, minute);

    // Waiting ends when what was missing is there again.
    if (cell.state === 'WAITING') {
      const supplied = cell.reason === 'Feeder empty' ? cell.feeder > 0 : stock.parts >= STOCK_RESTART;
      if (supplied) resume(cell, minute);
    }
    if (cell.state === 'RUNNING') {
      if (cell.feeder <= 0) stop(cell, minute, 'WAITING', 'Feeder empty', 0);
      else if (stock.parts < PARTS_PER_UNIT) stop(cell, minute, 'WAITING', 'No CNC parts in buffer', 0);
    }

    const running = cell.state === 'RUNNING';
    if (running) {
      cell.vacuum = Math.max(20, cell.vacuum - cell.vacuumLeak);
      // Low air pressure takes a little off every gripper.
      const reading = cell.vacuum - state.vacuumLoss + noise(0.6);
      cell.pickSuccess = Math.min(99.8, 99.6 - Math.max(0, 62 - cell.vacuum) * 0.55 + noise(0.2));
      stock.parts = Math.max(0, stock.parts - work(cell, stock.parts));

      if (reading <= LIMITS.vacuumFault) {
        stop(cell, minute, 'STOPPED', `Low vacuum at gripper, ${Math.round(reading)} kPa`, 18);
      } else if (reading <= LIMITS.vacuumWarning) {
        cell.maintenance = `gripper vacuum ${Math.round(reading)} kPa`;
      }
    }

    cell.motors = cell.motors.map((temperature, joint) => {
      const target = running ? 44 + (joint < 3 ? 8 : 2) + noise(1.5) : 33;
      return temperature + (target - temperature) * 0.08;
    });
    cell.energy += cell.power / 60;
    if (running) cell.serviceIn = Math.max(0, cell.serviceIn - 1 / 60);
  }

  function snapshot(cell, minute) {
    const units = cell.good + cell.rejected;
    const availability = cell.runMinutes / Math.max(1, minute - SHIFT_START);
    const ideal = cell.runMinutes * 60 / TARGET_CYCLE;
    const performance = ideal > 0 ? Math.min(1, units / ideal) : 0;
    const quality = units > 0 ? cell.good / units : 0;
    return {
      state: cell.state, mode: cell.state === 'STOPPED' ? 'PROTECTIVE STOP' : 'AUTO', program: cell.program,
      speedOverride: cell.speedOverride, toolSpeed: Math.round(cell.toolSpeed), payload: round(cell.payload),
      jointLoads: cell.loads.map(v => round(v)), motorTemperatures: cell.motors.map(v => round(v)),
      vacuum: round(cell.vacuum - (state.vacuumLoss || 0)), pickSuccess: round(cell.pickSuccess), serviceHours: Math.round(cell.serviceIn),
      serviceInterval: SERVICE_HOURS, cycleTime: round(cell.cycleTime), targetCycle: TARGET_CYCLE,
      feeder: Math.round(cell.feeder), power: round(cell.power), energy: round(cell.energy),
      runMinutes: cell.runMinutes, good: cell.good, rejected: cell.rejected, screwPass: cell.screwPass, screwFail: cell.screwFail,
      output: round(cell.output, 3), availability: round(availability, 3), performance: round(performance, 3),
      quality: round(quality, 3), alarm: cell.reason, since: cell.since, maintenance: cell.maintenance
    };
  }

  return {
    goodUnits: () => state.cells.reduce((total, cell) => total + cell.good, 0),

    // For what-if runs.
    switchOff(indexes, minute) {
      for (const i of indexes) {
        const cell = state.cells[i];
        stop(cell, minute, 'STOPPED', 'Switched off', 0);
        Object.assign(cell, { off: true, output: 0, power: 0 });
      }
    },

    restart() {
      Object.assign(state, {
        cells: Array.from({ length: 4 }, (_, i) => createCell(i)),
        stock: { parts: STOCK_CAPACITY }, occupancy: 3, entries: new Array(8).fill(0)
      });
    },

    // "machined" is the number of good parts the CNC cell finished this minute.
    step(minute, openingMinute, machined, vacuumLoss = 0) {
      state.vacuumLoss = vacuumLoss;
      const { cells, stock } = state;
      // What does not fit beside the line goes to the warehouse.
      stock.parts = Math.min(STOCK_CAPACITY, stock.parts + machined);

      if (minute === openingMinute - 4) cells[1].vacuumLeak = 2.2;
      if (minute === openingMinute + 14 && !cells[2].off) stop(cells[2], minute, 'STOPPED', 'Safety door open', 7);
      if (minute === openingMinute - 2) Object.assign(cells[3], { feeder: 17, feederRefillIn: 0, feederLate: 32 });

      // The cells take turns at the buffer, so a shortage is shared between them.
      for (let i = 0; i < cells.length; i++) {
        const cell = cells[(i + minute) % cells.length];
        if (!cell.off) stepCell(cell, minute, stock);
      }

      if (random() < 0.08) {
        const enter = state.occupancy <= 2 || (state.occupancy < CAPACITY && random() < 0.5);
        state.occupancy += enter ? 1 : -1;
        const hour = Math.floor((minute - SHIFT_START) / 60);
        if (enter && hour < state.entries.length) state.entries[hour]++;
      }
    },

    snapshot(minute) {
      return {
        occupancy: state.occupancy, entries: state.entries.slice(), stock: Math.round(state.stock.parts),
        stockCapacity: STOCK_CAPACITY, stockWarning: STOCK_WARNING,
        cells: state.cells.map(cell => snapshot(cell, minute))
      };
    }
  };
}

module.exports = { createAssembly, LIMITS };
