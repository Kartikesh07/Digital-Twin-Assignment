// The warehouse: wrapped pallets and supplier deliveries wait in staging, two forklifts put them
// away into six rack rows and pick pallets out again for dispatch.
'use strict';

const SHIFT_START = 14 * 60;
const CAPACITY = 5;
const ROW_SLOTS = 48;
const STAGING_SPACES = 15;
const PICKS_PLANNED = 60;
const PICK_EVERY = 8;

// Example limits for the simulation, battery charge in percent.
const LIMITS = { batteryWarning: 20, batteryCharge: 15, batteryFull: 80, stagingWarning: 8 };

const ROWS = ['A1', 'A2', 'B1', 'B2', 'C1', 'C2'];
const GOODS = ['Finished pumps', 'Gearbox units', 'Finished valves', 'Bearing sets', 'Bar stock', 'Fasteners'];

// A job is a pickup, the drive over, setting down and the drive back. Minutes spent in each phase.
const PUTAWAY = [['PICKUP', 1], ['TO_RACK', 2], ['AT_RACK', 1], ['TO_STAGING', 1]];
const PICK = [['TO_RACK', 1], ['AT_RACK', 1], ['TO_STAGING', 2], ['PICKUP', 1]];

function createWarehouse(random) {
  const noise = amount => (random() * 2 - 1) * amount;
  const round = (value, places = 1) => Number(value.toFixed(places));
  let w;

  function set(truck, minute, state, reason) {
    if (truck.state !== state || truck.reason !== reason) Object.assign(truck, { state, reason, since: minute });
  }

  function chooseRow(truck, forPick) {
    const open = truck.rows.filter(i => w.rows[i].flag === '' &&
      (forPick ? w.rows[i].stored > 0 : w.rows[i].stored < ROW_SLOTS));
    if (!open.length) return -1;
    // Store into the emptiest row, pick from the fullest.
    return open.reduce((best, i) => (forPick ? w.rows[i].stored > w.rows[best].stored
      : w.rows[i].stored < w.rows[best].stored) ? i : best);
  }

  function startJob(truck) {
    const pick = w.picksDue > 0;
    if (!pick && w.staging === 0) return;
    const row = chooseRow(truck, pick);
    if (row < 0) return;
    if (pick) w.picksDue--;
    truck.job = { kind: pick ? 'PICK' : 'PUTAWAY', row, section: Math.floor(random() * 6), step: 0, left: 0 };
    truck.job.left = (pick ? PICK : PUTAWAY)[0][1];
    truck.load = Math.round(420 + noise(160));
  }

  function advanceJob(truck, minute) {
    const job = truck.job;
    const phases = job.kind === 'PICK' ? PICK : PUTAWAY;
    if (--job.left > 0) return;
    const finished = phases[job.step][0];
    // The pallet leaves staging when it is lifted, and counts in the rack once set down.
    if (finished === 'PICKUP' && job.kind === 'PUTAWAY') w.staging = Math.max(0, w.staging - 1);
    if (finished === 'AT_RACK') {
      const row = w.rows[job.row];
      if (job.kind === 'PUTAWAY') {
        row.stored = Math.min(ROW_SLOTS, row.stored + 1);
        row.lastIn = minute;
      } else {
        row.stored = Math.max(0, row.stored - 1);
        row.lastOut = minute;
      }
    }
    if (++job.step >= phases.length) {
      w.moves++;
      w.movesNow++;
      truck.moves++;
      if (job.kind === 'PICK') w.picked++;
      truck.job = null;
      return;
    }
    job.left = phases[job.step][1];
  }

  function stepTruck(truck, minute) {
    truck.speed = 0;
    if (truck.checking > 0) {
      if (--truck.checking > 0) return set(truck, minute, 'STOPPED', 'Impact check after hitting a rack');
    }
    if (truck.charging) {
      truck.battery = Math.min(100, truck.battery + 1.6);
      if (truck.battery < LIMITS.batteryFull) return set(truck, minute, 'CHARGING', 'Charging');
      truck.charging = false;
    }
    // A forklift finishes its job before it goes to charge.
    if (!truck.job && truck.battery <= LIMITS.batteryCharge) {
      truck.charging = true;
      return set(truck, minute, 'CHARGING', 'Charging');
    }
    if (!truck.job) startJob(truck);
    if (!truck.job) return set(truck, minute, 'IDLE', 'No pallets to move');

    set(truck, minute, 'WORKING', '');
    const phase = (truck.job.kind === 'PICK' ? PICK : PUTAWAY)[truck.job.step][0];
    truck.speed = phase.startsWith('TO_') ? 2.4 + noise(0.3) : 0;
    truck.battery = Math.max(0, truck.battery - 0.3);
    truck.hours += 1 / 60;
    advanceJob(truck, minute);
  }

  function describe(truck) {
    const job = truck.job;
    const phases = job && (job.kind === 'PICK' ? PICK : PUTAWAY);
    const phase = truck.state === 'CHARGING' ? 'CHARGER' : job ? phases[job.step][0] : 'PICKUP';
    const carrying = !!job && (job.kind === 'PICK'
      ? phase === 'TO_STAGING' || phase === 'PICKUP'
      : phase === 'TO_RACK' || phase === 'AT_RACK');
    return {
      state: truck.state, reason: truck.reason, since: truck.since, phase, loaded: carrying,
      task: !job ? '' : job.kind === 'PICK' ? 'Picking for dispatch' : 'Putting away',
      row: job ? job.row : -1, section: job ? job.section : 0, battery: round(truck.battery),
      speed: round(truck.speed), load: carrying ? truck.load : 0, hours: round(truck.hours), moves: truck.moves,
      impacts: truck.impacts
    };
  }

  const truck = (rows, battery, hours) => ({
    rows, battery, hours, state: 'IDLE', reason: '', since: SHIFT_START, job: null, speed: 0, load: 0,
    moves: 0, impacts: 0, checking: 0, charging: false
  });

  return {
    pickedPallets: () => w.picked,

    restart() {
      w = {
        occupancy: 2, entries: new Array(8).fill(0), staging: 7, received: 0, picked: 0, picksDue: 0,
        moves: 0, movesNow: 0, temperature: 18,
        rows: [34, 30, 37, 22, 29, 47].map((stored, i) => ({
          name: ROWS[i], stored, goods: GOODS[i], lastIn: SHIFT_START, lastOut: SHIFT_START,
          load: 610 + i * 35, flag: ''
        })),
        forklifts: [truck([0, 1, 2], 94, 1204), truck([3, 4, 5], 68, 987)]
      };
    },

    // "packed" is the number of pallets packaging has wrapped so far.
    step(minute, openingMinute, packed) {
      w.movesNow = 0;
      w.staging += packed - w.received;
      w.received = packed;
      // Now and then a supplier delivers, and a truck brings several pallets at once.
      if (random() < 0.004) w.staging++;
      // A supplier truck just before the twin usually connects, so staging has something to show.
      if (minute === openingMinute - 1) w.staging += 9;
      if (minute === openingMinute + 22) w.staging += 3;
      w.staging = Math.min(STAGING_SPACES, w.staging);
      if (minute % PICK_EVERY === 0) w.picksDue++;

      const [first, second] = w.forklifts;
      if (minute === openingMinute - 2) second.battery = 20.5;
      if (minute === openingMinute + 9) {
        first.checking = 7;
        first.impacts++;
        w.rows[2].flag = 'Upright to be inspected';
      }
      if (minute === openingMinute + 41) w.rows[2].flag = '';

      w.forklifts.forEach(t => stepTruck(t, minute));
      w.temperature += (18 - w.temperature) * 0.1 + noise(0.12);

      if (random() < 0.06) {
        const enter = w.occupancy <= 1 || (w.occupancy < CAPACITY && random() < 0.5);
        w.occupancy += enter ? 1 : -1;
        const hour = Math.floor((minute - SHIFT_START) / 60);
        if (enter && hour < w.entries.length) w.entries[hour]++;
      }
    },

    snapshot() {
      return {
        occupancy: w.occupancy, entries: w.entries.slice(), staging: w.staging, stagingSpaces: STAGING_SPACES,
        stagingWarning: LIMITS.stagingWarning, rowSlots: ROW_SLOTS, picked: w.picked, planned: PICKS_PLANNED,
        moves: w.moves, movesNow: w.movesNow, temperature: round(w.temperature),
        rows: w.rows.map(row => ({ ...row })), forklifts: w.forklifts.map(describe)
      };
    }
  };
}

module.exports = { createWarehouse };
