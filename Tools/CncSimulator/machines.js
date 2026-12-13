// The simulated CNC cell. It plays the part of the machine controllers, the added sensors and the
// server that applies limits and computes OEE. The Unity twin only receives and displays the result.
'use strict';

const { createAssembly } = require('./assembly');
const { createQuality } = require('./quality');
const { createPackaging } = require('./packaging');
const { createWarehouse } = require('./warehouse');
const { createDispatch } = require('./dispatch');
const { createUtilities } = require('./utilities');
const { createOffice } = require('./office');

const SHIFT_START = 14 * 60;
const SHIFT_END = 22 * 60;
const OPENING_MINUTE = 17 * 60 + 18;
const CAPACITY = 12;
const SCRAP_CHANCE = 0.12;
const REPAIR_MINUTES = 22;
const HEALTHY_WEAR = 0.05;

// Example limits for the simulation, not ratings of a real machine.
const LIMITS = { temperatureWarning: 70, temperatureFault: 80, vibrationWarning: 2.5, vibrationFault: 4 };

const JOBS = ['Pump housing', 'Bearing cap', 'Gear blank', 'Valve body',
  'Flange plate', 'Motor bracket', 'Shaft collar', 'Manifold'];

function createCell() {
  let seed = 7;
  let minute;
  let occupancy;
  let entries;
  let machines;
  let frames;
  // Draws from its own stream so that adding the cells leaves the CNC story unchanged.
  let assemblySeed = 11;
  const assembly = createAssembly(() => {
    assemblySeed = (assemblySeed * 48271) % 2147483647;
    return assemblySeed / 2147483647;
  });

  const random = () => {
    seed = (seed * 48271) % 2147483647;
    return seed / 2147483647;
  };
  const noise = amount => (random() * 2 - 1) * amount;
  const round = (value, places = 1) => Number(value.toFixed(places));

  let qualitySeed = 23;
  const quality = createQuality(() => {
    qualitySeed = (qualitySeed * 48271) % 2147483647;
    return qualitySeed / 2147483647;
  });

  let packagingSeed = 31;
  const packaging = createPackaging(() => {
    packagingSeed = (packagingSeed * 48271) % 2147483647;
    return packagingSeed / 2147483647;
  });

  let warehouseSeed = 41;
  const warehouse = createWarehouse(() => {
    warehouseSeed = (warehouseSeed * 48271) % 2147483647;
    return warehouseSeed / 2147483647;
  });

  let dispatchSeed = 43;
  const dispatch = createDispatch(() => {
    dispatchSeed = (dispatchSeed * 48271) % 2147483647;
    return dispatchSeed / 2147483647;
  });

  let utilitiesSeed = 47;
  const utilities = createUtilities(() => {
    utilitiesSeed = (utilitiesSeed * 48271) % 2147483647;
    return utilitiesSeed / 2147483647;
  });

  let officeSeed = 53;
  const office = createOffice(() => {
    officeSeed = (officeSeed * 48271) % 2147483647;
    return officeSeed / 2147483647;
  });

  function createMachine(i) {
    const cycleMinutes = 3 + i % 3;
    return {
      state: 'RUNNING', reason: '', alarmCode: '', since: SHIFT_START, remaining: 0, maintenance: '',
      job: JOBS[i], program: `O${4100 + i * 17}`, block: 10, tool: 1 + i % 6,
      cycleMinutes, cycleDone: 0, batch: 4 + cycleMinutes,
      partTarget: Math.round((4 + cycleMinutes) / cycleMinutes * 420 / 10) * 10,
      good: 0, rejected: 0, runMinutes: 0, cuttingMinutes: 0, energy: 0,
      temperature: 38, vibration: 0, power: 0, coolant: 92 - i * 4, toolLife: i === 6 ? 52 : 96 - i * 5,
      spindleSpeed: 0, spindleOverride: 100, spindleLoad: 0, feedRate: 0, feedOverride: 100,
      loadX: 0, loadY: 0, loadZ: 0, output: 0,
      // Hidden wear, 0 to 1. It is what pushes the temperature and vibration readings up.
      coolingWear: HEALTHY_WEAR, coolingRate: 0.0003 + (i % 4) * 0.0001,
      // CNC-06 has a bearing that is wearing quickly, CNC-07 one that is wearing slowly.
      bearingWear: i === 5 ? 0.16 : HEALTHY_WEAR,
      bearingRate: i === 5 ? 0.0016 : i === 6 ? 0.0011 : 0.0003,
      temperatureTrail: [], vibrationTrail: []
    };
  }

  function stop(machine, state, reason, minutes, alarmCode = '') {
    Object.assign(machine, { state, reason, alarmCode, since: minute, remaining: minutes });
    Object.assign(machine, { spindleSpeed: 0, spindleLoad: 0, feedRate: 0, loadX: 0, loadY: 0, loadZ: 0 });
    machine.vibration = state === 'IDLE' ? 0.12 : 0;
    machine.power = state === 'IDLE' ? 2.6 : state === 'FAULT' ? 0.8 : 0;
    machine.temperatureTrail.length = 0;
    machine.vibrationTrail.length = 0;
  }

  function resume(machine) {
    // Repairs and planned maintenance put the worn parts right.
    if (machine.state === 'FAULT' || machine.state === 'OFFLINE') {
      machine.maintenance = '';
      if (machine.coolingWear > 0.4) Object.assign(machine, { coolingWear: HEALTHY_WEAR, coolingRate: 0.0004 });
      if (machine.bearingWear > 0.3) Object.assign(machine, { bearingWear: HEALTHY_WEAR, bearingRate: 0.0003 });
    }
    Object.assign(machine, { state: 'RUNNING', reason: '', alarmCode: '', since: minute });
  }

  function cut(machine) {
    machine.runMinutes++;
    machine.coolingWear = Math.min(1, machine.coolingWear + machine.coolingRate);
    machine.bearingWear = Math.min(1, machine.bearingWear + machine.bearingRate);

    // The operator turns the feed down on a machine that is due for maintenance.
    machine.feedOverride = machine.maintenance ? 90 : 100;
    machine.spindleSpeed = 8200 + noise(400);
    machine.spindleLoad = 62 + noise(12);
    machine.feedRate = (1450 + noise(120)) * machine.feedOverride / 100;
    machine.loadX = 34 + noise(9);
    machine.loadY = 29 + noise(8);
    machine.loadZ = 45 + noise(11);
    machine.power = 17 + noise(3);
    machine.block = 10 + Math.round(machine.cycleDone * 40) * 10;
    // The first minute of each cycle is loading the fixture, not cutting.
    if (machine.cycleDone > 0.001) machine.cuttingMinutes++;

    // Each cycle machines a fixture of several parts.
    machine.output = (machine.batch - SCRAP_CHANCE) / machine.cycleMinutes;
    machine.cycleDone += 1 / machine.cycleMinutes;
    if (machine.cycleDone >= 0.999) {
      machine.cycleDone = 0;
      const scrap = random() < SCRAP_CHANCE ? 1 : 0;
      machine.good += machine.batch - scrap;
      machine.rejected += scrap;
      machine.toolLife = Math.max(0, machine.toolLife - 0.9);
      machine.coolant = machine.coolant < 35 ? 95 : machine.coolant - 0.25;
    }
  }

  // A reading past its fault limit trips the machine; the alarm records the reading that did it.
  function checkLimits(machine) {
    const temperature = `${Math.round(machine.temperature)} °C`;
    const vibration = `${machine.vibration.toFixed(1)} mm/s`;
    if (machine.temperature >= LIMITS.temperatureFault) {
      stop(machine, 'FAULT', `Spindle overheat, ${temperature}`, REPAIR_MINUTES, 'SP-9001');
    } else if (machine.vibration >= LIMITS.vibrationFault) {
      stop(machine, 'FAULT', `High vibration, ${vibration}`, REPAIR_MINUTES, 'SV-0436');
    } else if (machine.temperature >= LIMITS.temperatureWarning) {
      machine.maintenance = `temp ${temperature}`;
    } else if (machine.vibration >= LIMITS.vibrationWarning) {
      machine.maintenance = `vibration ${vibration}`;
    }
  }

  function stepMachine(machine) {
    machine.output = 0;
    if (machine.state !== 'RUNNING' && --machine.remaining <= 0) resume(machine);

    if (machine.state === 'RUNNING') {
      if (machine.toolLife < 8) stop(machine, 'IDLE', 'Tool change', 6);
      else if (random() < 0.004) stop(machine, 'IDLE', 'Waiting for operator', 5);
    }
    if (machine.reason === 'Tool change' && machine.remaining === 1) {
      machine.toolLife = 100;
      machine.tool = machine.tool % 6 + 1;
    }

    const running = machine.state === 'RUNNING';
    if (running) cut(machine);

    // Warmer chilled water means warmer spindles.
    const target = running ? 50 + 38 * machine.coolingWear + utilities.spindleOffset() + noise(1.5)
      : machine.state === 'OFFLINE' ? 24 : 33;
    machine.temperature += (target - machine.temperature) * 0.18;
    if (running) {
      machine.vibration = 1.2 + 3.4 * machine.bearingWear + noise(0.08);
      machine.temperatureTrail.push(machine.temperature);
      machine.vibrationTrail.push(machine.vibration);
      if (machine.temperatureTrail.length > 8) machine.temperatureTrail.shift();
      if (machine.vibrationTrail.length > 35) machine.vibrationTrail.shift();
      checkLimits(machine);
    }
    machine.energy += machine.power / 60;
  }

  // Power drawn by each production area, from what it is doing this minute.
  function zonePower() {
    const sum = list => list.reduce((total, item) => total + item.power, 0);
    const packing = packaging.snapshot();
    const working = [...packing.tables, ...packing.lines, ...packing.wrappers]
      .filter(station => station.state === 'RUNNING').length;
    const charging = warehouse.snapshot().forklifts.filter(f => f.state === 'CHARGING').length;
    const loading = dispatch.snapshot(minute).forklift.state === 'WORKING';
    return [sum(machines), sum(assembly.snapshot(minute).cells), 9 + office.power(), 5 + working * 1.6, 8 + charging * 9,
      loading ? 7 : 4];
  }

  // A switched-off machine carries a shadow that runs on as if nothing had happened. It takes the same
  // random draws, so the rest of the factory is not shuffled just because one machine stopped.
  const live = i => machines[i].shadow || machines[i];

  function switchOff(off) {
    for (const i of off.machines) {
      const shadow = machines[i];
      machines[i] = { ...shadow, shadow, temperatureTrail: [], vibrationTrail: [] };
      stop(machines[i], 'OFFLINE', 'Switched off', 0);
      machines[i].output = 0;
    }
    assembly.switchOff(off.cells, minute);
    if (off.compressor) utilities.switchOffCompressor();
  }

  function stepCell() {
    minute++;
    if (minute === OPENING_MINUTE - 14) stop(live(4), 'IDLE', 'Waiting for material', 34);
    if (minute === OPENING_MINUTE - 40) stop(live(7), 'OFFLINE', 'Planned maintenance', 90);
    // A late bar stock delivery idles two machines, long enough to empty the buffer to assembly.
    if (minute === OPENING_MINUTE + 26) {
      for (const machine of [live(0), live(1)]) {
        if (machine.state === 'RUNNING') stop(machine, 'IDLE', 'Waiting for bar stock', 34);
      }
    }
    // CNC-03 starts losing coolant flow; its temperature then climbs through both limits.
    if (minute === OPENING_MINUTE - 6) Object.assign(live(2), { coolingWear: 0.66, coolingRate: 0.015 });

    const goodBefore = machines.reduce((total, machine) => total + machine.good, 0);
    machines.forEach(machine => stepMachine(machine.shadow || machine));
    const machined = machines.reduce((total, machine) => total + machine.good, 0) - goodBefore;
    assembly.step(minute, OPENING_MINUTE, machined, utilities.vacuumLoss());
    quality.step(minute, OPENING_MINUTE, assembly.goodUnits(), machines);
    packaging.step(minute, OPENING_MINUTE, quality.passedUnits());
    warehouse.step(minute, OPENING_MINUTE, packaging.palletsWrapped());
    dispatch.step(minute, OPENING_MINUTE, warehouse.pickedPallets());
    office.step(minute, OPENING_MINUTE, utilities.indoor());
    utilities.step(minute, OPENING_MINUTE, zonePower());

    const hour = Math.floor((minute - SHIFT_START) / 60);
    if (random() < 0.11) {
      const enter = occupancy <= 3 || (occupancy < CAPACITY && random() < 0.5);
      occupancy += enter ? 1 : -1;
      if (enter && hour < entries.length) entries[hour]++;
    }
    frames.push(frame());
  }

  // Minutes until the reading reaches its fault limit if it keeps rising as it has been, or -1.
  function minutesToLimit(trail, window, limit, minimumValue, minimumSlope, maximumMinutes) {
    if (trail.length < window + 5) return -1;
    const average = from => trail.slice(from, from + 5).reduce((a, b) => a + b, 0) / 5;
    const now = average(trail.length - 5);
    const slope = (now - average(trail.length - 5 - window)) / window;
    // A machine warming up after a stop also rises, so readings still in the normal band are ignored.
    if (now < minimumValue || slope < minimumSlope) return -1;
    const minutes = Math.ceil((limit - now) / slope);
    return minutes > maximumMinutes ? -1 : Math.max(1, minutes);
  }

  function snapshot(machine) {
    const running = machine.state === 'RUNNING';
    const parts = machine.good + machine.rejected;
    const availability = machine.runMinutes / Math.max(1, minute - SHIFT_START);
    const ideal = machine.runMinutes / machine.cycleMinutes * machine.batch;
    const performance = ideal > 0 ? Math.min(1, parts / ideal) : 0;
    const quality = parts > 0 ? machine.good / parts : 0;
    return {
      state: machine.state, mode: machine.state === 'OFFLINE' ? '—' : machine.state === 'FAULT' ? 'JOG' : 'AUTO',
      job: machine.job, program: machine.program, block: machine.block, tool: machine.tool,
      spindleSpeed: Math.round(machine.spindleSpeed), spindleOverride: machine.spindleOverride,
      spindleLoad: round(machine.spindleLoad), feedRate: Math.round(machine.feedRate),
      feedOverride: machine.feedOverride, loadX: round(machine.loadX), loadY: round(machine.loadY),
      loadZ: round(machine.loadZ), temperature: round(machine.temperature),
      vibration: round(machine.vibration, 2), coolant: round(machine.coolant), toolLife: round(machine.toolLife),
      power: round(machine.power), energy: round(machine.energy), cycleProgress: round(machine.cycleDone, 3),
      cycleMinutes: machine.cycleMinutes, partTarget: machine.partTarget, good: machine.good,
      rejected: machine.rejected, output: round(machine.output, 3), runMinutes: machine.runMinutes,
      cuttingMinutes: machine.cuttingMinutes, availability: round(availability, 3),
      performance: round(performance, 3), quality: round(quality, 3),
      alarmCode: machine.alarmCode, alarm: running ? '' : machine.reason, since: machine.since,
      maintenance: machine.maintenance,
      minutesToTempLimit: running
        ? minutesToLimit(machine.temperatureTrail, 3, LIMITS.temperatureFault, 64, 0.25, 120) : -1,
      minutesToVibrationLimit: running
        ? minutesToLimit(machine.vibrationTrail, 30, LIMITS.vibrationFault, 1.8, 0.002, 600) : -1
    };
  }

  function frame() {
    return {
      minute, occupancy, entries: entries.slice(), machines: machines.map(snapshot),
      assembly: assembly.snapshot(minute), quality: quality.snapshot(), packaging: packaging.snapshot(),
      warehouse: warehouse.snapshot(), dispatch: dispatch.snapshot(minute),
      utilities: utilities.snapshot(), office: office.snapshot(minute)
    };
  }

  function restart() {
    seed = 7;
    minute = SHIFT_START;
    occupancy = 5;
    entries = new Array((SHIFT_END - SHIFT_START) / 60).fill(0);
    machines = Array.from({ length: 8 }, (_, i) => createMachine(i));
    frames = [];
    assemblySeed = 11;
    assembly.restart();
    qualitySeed = 23;
    quality.restart();
    packagingSeed = 31;
    packaging.restart();
    warehouseSeed = 41;
    warehouse.restart();
    dispatchSeed = 43;
    dispatch.restart();
    utilitiesSeed = 47;
    utilities.restart();
    officeSeed = 53;
    office.restart();
    // Play the shift forward so there is history as soon as a twin connects.
    while (minute < OPENING_MINUTE) stepCell();
  }

  restart();

  return {
    history: () => ({ type: 'history', frames }),
    // For what-if runs, which go on past the end of the shift instead of starting over.
    minute: () => minute,
    latest: () => frames[frames.length - 1],
    advance() {
      stepCell();
      return frames[frames.length - 1];
    },
    switchOff,
    // Advances one minute. At the end of the shift it starts over and sends the new history.
    step() {
      if (minute >= SHIFT_END) {
        restart();
        return { type: 'history', frames };
      }
      stepCell();
      return { type: 'frame', frames: [frames[frames.length - 1]] };
    }
  };
}

module.exports = { createCell, LIMITS, SHIFT_END };
