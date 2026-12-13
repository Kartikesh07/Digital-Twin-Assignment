// Quality inspection and the lab. Assembled units queue for final inspection, and the coordinate
// measuring machine (CMM) checks sample parts from each CNC machine, so a worn tool shows up here
// as dimensions drifting out of tolerance.
'use strict';

const SHIFT_START = 14 * 60;
const CAPACITY = 6;
const DESK_RATE = 11;
const QUEUE_WARNING = 40;
const MEASURE_MINUTES = 3;
const DEFECTS = ['Loose fastener', 'Misplaced part', 'Surface scratch', 'Out of tolerance'];

// Features checked on every CNC sample. Deviation and tolerance are in micrometres.
const FEATURES = [
  { name: 'Bore diameter', tolerance: 40, sensitivity: 1.0 },
  { name: 'Boss diameter', tolerance: 45, sensitivity: -0.8 },
  { name: 'Hole position', tolerance: 60, sensitivity: 0.6 },
  { name: 'Face flatness', tolerance: 30, sensitivity: 0.4 }
];

// Below this much tool life left, the cut size starts to drift.
const WORN_TOOL = 45;

function createQuality(random) {
  const noise = amount => (random() * 2 - 1) * amount;
  const round = (value, places = 1) => Number(value.toFixed(places));
  let q;

  const poissonLike = expected => Math.floor(expected) + (random() < expected % 1 ? 1 : 0);

  function measure(minute, machines, index) {
    const machine = machines[index];
    const drift = Math.max(0, WORN_TOOL - machine.toolLife) * 1.6;
    const features = FEATURES.map(f => ({
      name: f.name, tolerance: f.tolerance, deviation: round(drift * f.sensitivity + noise(f.tolerance * 0.22))
    }));
    const worst = Math.max(...features.map(f => Math.abs(f.deviation) / f.tolerance * 100));
    q.cmm.samples++;
    if (worst > 100) q.cmm.failed++;
    Object.assign(q.cmm, {
      machine: index + 1, job: machine.job, measuredAt: minute, features,
      toolLife: Math.round(machine.toolLife), result: worst > 100 ? 'FAIL' : worst > 75 ? 'NEAR LIMIT' : 'PASS'
    });
    q.cmm.worstByMachine[index] = Math.round(worst);
  }

  // Machines are sampled in turn, and a suspect one again every other sample.
  function nextSample(machines) {
    const suspect = q.cmm.worstByMachine.findIndex((worst, i) => worst > 75 && machines[i].state === 'RUNNING');
    if (suspect >= 0 && q.cmm.machine !== suspect + 1) return suspect;
    for (let tries = 0; tries < machines.length; tries++) {
      q.turn = (q.turn + 1) % machines.length;
      if (machines[q.turn].state !== 'OFFLINE') break;
    }
    return q.turn;
  }

  function stepDesk(minute, openingMinute) {
    const desk = q.desk;
    desk.checkedNow = 0;
    const onBreak = minute >= openingMinute + 12 && minute < openingMinute + 26;
    if (onBreak) Object.assign(desk, { state: 'IDLE', reason: 'Inspector on break' });
    else if (q.queue === 0) Object.assign(desk, { state: 'WAITING', reason: 'No units to inspect' });
    else Object.assign(desk, { state: 'RUNNING', reason: '' });
    if (desk.state !== 'RUNNING') return;

    const count = Math.min(q.queue, DESK_RATE + Math.round(noise(1)));
    q.queue -= count;
    q.checked += count;
    desk.checkedNow = count;

    const drifting = q.cmm.worstByMachine.some(worst => worst > 100);
    const rates = [0.006, 0.005, 0.004, drifting ? 0.02 : 0.001];
    let failed = 0;
    rates.forEach((rate, type) => {
      const found = Math.min(count - failed, poissonLike(count * rate));
      q.defects[type] += found;
      failed += found;
    });
    q.failed += failed;
    q.passed += count - failed;
  }

  return {
    passedUnits: () => q.passed,

    restart() {
      q = {
        occupancy: 3, entries: new Array(8).fill(0), queue: 14, checked: 0, passed: 0, failed: 0,
        defects: [0, 0, 0, 0], temperature: 20, humidity: 45, turn: -1, assembled: 0,
        desk: { state: 'RUNNING', reason: '', checkedNow: 0 },
        plate: { state: 'IDLE', checks: 0, failed: 0, flatness: 9, measuredAt: SHIFT_START },
        cmm: {
          state: 'RUNNING', machine: 1, job: '', measuredAt: SHIFT_START, toolLife: 100, result: 'PASS',
          features: FEATURES.map(f => ({ name: f.name, tolerance: f.tolerance, deviation: 0 })),
          samples: 0, failed: 0, progress: 0, worstByMachine: new Array(8).fill(-1),
          calibrationDays: 18
        }
      };
    },

    // "assembled" is the number of good units built so far; "machines" are the CNC machines.
    step(minute, openingMinute, assembled, machines) {
      q.queue += assembled - q.assembled;
      q.assembled = assembled;

      // One sample takes a few minutes. Timed so CNC-04 is measured just after its tool wears.
      const phase = (minute - openingMinute + 300 - 2) % MEASURE_MINUTES;
      q.cmm.progress = (phase + 1) / MEASURE_MINUTES;
      if (minute === openingMinute - 7) q.turn = 2;
      if (phase === MEASURE_MINUTES - 1) measure(minute, machines, nextSample(machines));

      // A hand check on the surface plate every so often.
      const plate = q.plate;
      plate.state = minute % 12 < 4 ? 'RUNNING' : 'IDLE';
      if (minute % 12 === 3) {
        plate.checks++;
        plate.flatness = round(11 + noise(6));
        plate.measuredAt = minute;
      }

      stepDesk(minute, openingMinute);

      // Measuring is specified at 20 degrees. A door left open lets the lab warm up for a while.
      const doorOpen = minute >= openingMinute + 20 && minute < openingMinute + 32;
      q.temperature += ((doorOpen ? 22.4 : 20) - q.temperature) * 0.12 + noise(0.05);
      q.humidity += ((doorOpen ? 56 : 45) - q.humidity) * 0.1 + noise(0.4);

      if (random() < 0.07) {
        const enter = q.occupancy <= 2 || (q.occupancy < CAPACITY && random() < 0.5);
        q.occupancy += enter ? 1 : -1;
        const hour = Math.floor((minute - SHIFT_START) / 60);
        if (enter && hour < q.entries.length) q.entries[hour]++;
      }
    },

    snapshot() {
      return {
        occupancy: q.occupancy, entries: q.entries.slice(), queue: q.queue, queueWarning: QUEUE_WARNING,
        assembled: q.assembled, inspected: q.checked, passed: q.passed, failed: q.failed,
        checkedNow: q.desk.checkedNow, defectNames: DEFECTS, defects: q.defects.slice(),
        temperature: round(q.temperature, 2), humidity: round(q.humidity),
        deskState: q.desk.state, deskReason: q.desk.reason,
        plate: { ...q.plate },
        cmm: {
          ...q.cmm, features: q.cmm.features, worstByMachine: q.cmm.worstByMachine.slice(),
          progress: round(q.cmm.progress, 3)
        }
      };
    }
  };
}

module.exports = { createQuality };
