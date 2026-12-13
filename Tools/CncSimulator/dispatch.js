// Dispatch: pallets picked in the warehouse wait in the lanes, a dock forklift loads them into a
// truck over the dock leveller, and the truck leaves when it is full.
'use strict';

const SHIFT_START = 14 * 60;
const CAPACITY = 5;
const TRUCK_PALLETS = 8;
const LANE_SPACES = 18;
const PALLETS_PLANNED = 64;
const AWAY_MINUTES = 8;
const DRIVE_MINUTES = 3;
const LOAD = [['PICKUP', 1], ['TO_DOCK', 2], ['AT_DOCK', 1], ['RETURN', 1]];
const DESTINATIONS = ['Pune depot', 'Nashik plant', 'Mumbai port', 'Aurangabad hub'];

// Example limits for the simulation. Dock leveller hydraulic pressure in bar.
const LIMITS = { pressureNormal: 150, pressureWarning: 125, pressureFault: 105, lanesWarning: 9 };

function createDispatch(random) {
  const noise = amount => (random() * 2 - 1) * amount;
  const round = (value, places = 1) => Number(value.toFixed(places));
  let d;

  function set(item, minute, state, reason) {
    if (item.state !== state || item.reason !== reason) Object.assign(item, { state, reason, since: minute });
  }

  function newTruck(number) {
    return {
      number, order: `SO-${4100 + number}`, destination: DESTINATIONS[number % DESTINATIONS.length],
      onBoard: 0, weight: 0, dockedAt: 0, lateBy: 0, timer: 0
    };
  }

  function depart(minute) {
    const truck = d.truck;
    set(truck, minute, 'DEPARTING', 'Leaving the yard');
    truck.timer = DRIVE_MINUTES;
    d.trucksGone++;
    d.shipped += truck.onBoard;
    if (truck.lateBy === 0) d.onTime++;
  }

  function stepTruck(minute) {
    const truck = d.truck;
    if (truck.timer > 0) truck.timer--;
    if (truck.state === 'DOCKED') {
      // It does not leave while the forklift is carrying a pallet to it.
      if (truck.onBoard >= TRUCK_PALLETS && !d.forklift.job) depart(minute);
    } else if (truck.state === 'DEPARTING' && truck.timer === 0) {
      const wait = AWAY_MINUTES + d.delay;
      Object.assign(truck, newTruck(truck.number + 1), { lateBy: d.delay });
      d.delay = 0;
      truck.timer = wait;
      set(truck, minute, 'AWAY', truck.lateBy ? `Truck running ${truck.lateBy} min late` : 'Next truck on its way');
    } else if (truck.state === 'AWAY' && truck.timer === 0) {
      truck.timer = DRIVE_MINUTES;
      set(truck, minute, 'ARRIVING', 'Reversing to the dock');
    } else if (truck.state === 'ARRIVING' && truck.timer === 0) {
      truck.dockedAt = minute;
      set(truck, minute, 'DOCKED', '');
    }
  }

  function stepLeveller(minute) {
    const dock = d.leveller;
    if (dock.repair > 0 && --dock.repair === 0) {
      Object.assign(dock, { pressure: LIMITS.pressureNormal, fall: 0, maintenance: '' });
    }
    if (dock.repair > 0) return;
    const docked = d.truck.state === 'DOCKED';
    set(dock, minute, docked ? 'RUNNING' : 'IDLE', docked ? '' : 'Stowed, no truck');
    if (docked && d.truck.since === minute) dock.cycles++;
    dock.pressure = dock.fall > 0 ? dock.pressure - dock.fall : LIMITS.pressureNormal + noise(2);
    if (dock.pressure <= LIMITS.pressureFault) {
      dock.repair = 8;
      set(dock, minute, 'STOPPED', `Hydraulic pressure lost, ${Math.round(dock.pressure)} bar`);
    } else if (dock.pressure <= LIMITS.pressureWarning) {
      dock.maintenance = `pressure ${Math.round(dock.pressure)} bar`;
    }
  }

  function stepForklift(minute) {
    const lift = d.forklift;
    if (lift.pause > 0 && --lift.pause > 0) return set(lift, minute, 'STOPPED', 'Wrong pallet scanned, returning it');
    if (!lift.job) {
      const ready = d.truck.state === 'DOCKED' && d.leveller.state === 'RUNNING' && d.truck.onBoard < TRUCK_PALLETS;
      if (!ready) return set(lift, minute, 'IDLE', d.leveller.state === 'STOPPED' ? 'Dock out of use' : 'No truck to load');
      if (d.waiting === 0) return set(lift, minute, 'IDLE', 'No pallets waiting');
      lift.job = { step: 0, left: LOAD[0][1], load: Math.round(430 + noise(150)) };
    }
    // The dock cannot be crossed while the leveller is out of use.
    if (d.leveller.state === 'STOPPED') return set(lift, minute, 'IDLE', 'Dock out of use');

    set(lift, minute, 'WORKING', '');
    lift.battery = Math.max(20, lift.battery - 0.15);
    lift.hours += 1 / 60;
    if (--lift.job.left > 0) return;
    const finished = LOAD[lift.job.step][0];
    if (finished === 'PICKUP') d.waiting = Math.max(0, d.waiting - 1);
    if (finished === 'AT_DOCK') {
      d.truck.onBoard++;
      d.truck.weight += lift.job.load;
      d.movesNow++;
      d.loaded++;
      lift.moves++;
    }
    if (++lift.job.step >= LOAD.length) lift.job = null;
    else lift.job.left = LOAD[lift.job.step][1];
  }

  function describe() {
    const lift = d.forklift;
    const phase = lift.job ? LOAD[lift.job.step][0] : 'PICKUP';
    const carrying = !!lift.job && (phase === 'TO_DOCK' || phase === 'AT_DOCK');
    return {
      state: lift.state, reason: lift.reason, since: lift.since, phase, loaded: carrying,
      task: lift.job ? 'Loading the truck' : '', row: -1, section: 0, battery: round(lift.battery),
      speed: phase === 'TO_DOCK' || phase === 'RETURN' ? 1.6 : 0, load: carrying ? lift.job.load : 0,
      hours: round(lift.hours), moves: lift.moves, impacts: 0
    };
  }

  return {
    restart() {
      d = {
        occupancy: 2, entries: new Array(8).fill(0), waiting: 10, picked: 0, loaded: 0, shipped: 0,
        trucksGone: 0, onTime: 0, movesNow: 0, delay: 0,
        truck: { ...newTruck(1), state: 'DOCKED', reason: '', since: SHIFT_START, dockedAt: SHIFT_START },
        leveller: {
          state: 'RUNNING', reason: '', since: SHIFT_START, pressure: LIMITS.pressureNormal, fall: 0, repair: 0,
          cycles: 1, maintenance: ''
        },
        forklift: {
          state: 'IDLE', reason: '', since: SHIFT_START, job: null, pause: 0, battery: 96, hours: 512, moves: 0
        }
      };
    },

    // "picked" is the number of pallets the warehouse has picked for dispatch so far.
    step(minute, openingMinute, picked) {
      d.movesNow = 0;
      d.waiting = Math.min(LANE_SPACES, d.waiting + picked - d.picked);
      d.picked = picked;

      // The truck at the dock leaves early in the demo, and the one after it is held up.
      if (minute === openingMinute + 4 && d.truck.state === 'DOCKED') {
        d.delay = 14;
        d.forklift.job = null;
        depart(minute);
      }
      if (minute === openingMinute + 4) d.waiting = Math.min(LANE_SPACES, d.waiting + 5);
      if (minute === openingMinute + 36) d.forklift.pause = 4;
      if (minute === openingMinute + 41) d.leveller.fall = 9;

      stepTruck(minute);
      stepLeveller(minute);
      stepForklift(minute);

      if (random() < 0.06) {
        const enter = d.occupancy <= 1 || (d.occupancy < CAPACITY && random() < 0.5);
        d.occupancy += enter ? 1 : -1;
        const hour = Math.floor((minute - SHIFT_START) / 60);
        if (enter && hour < d.entries.length) d.entries[hour]++;
      }
    },

    snapshot(minute) {
      const truck = d.truck;
      return {
        occupancy: d.occupancy, entries: d.entries.slice(), waiting: d.waiting, laneSpaces: LANE_SPACES,
        lanesWarning: LIMITS.lanesWarning, shipped: d.shipped, planned: PALLETS_PLANNED, loaded: d.loaded,
        trucksGone: d.trucksGone, onTime: d.onTime, movesNow: d.movesNow,
        truck: {
          state: truck.state, reason: truck.reason, since: truck.since, order: truck.order,
          destination: truck.destination, onBoard: truck.onBoard, capacity: TRUCK_PALLETS, weight: truck.weight,
          minutesAtDock: truck.state === 'DOCKED' ? minute - truck.dockedAt : 0, lateBy: truck.lateBy
        },
        leveller: {
          state: d.leveller.state, reason: d.leveller.reason, since: d.leveller.since,
          pressure: round(d.leveller.pressure), cycles: d.leveller.cycles, maintenance: d.leveller.maintenance
        },
        forklift: describe()
      };
    }
  };
}

module.exports = { createDispatch };
