// Utilities and building services: the transformer and panels that feed every zone, compressed air,
// chilled water and the rooftop air handling. The factory's power is added up from the zones.
'use strict';

const SHIFT_START = 14 * 60;
const CAPACITY = 3;
const TRANSFORMER_KVA = 500;
const POWER_FACTOR = 0.93;
const ENERGY_BUDGET = 2200;

// Example limits for the simulation: oil and water in °C, air in bar, filter condition in percent.
const LIMITS = { oilWarning: 95, oilTrip: 105, pressureWarning: 6.2, supplyWarning: 9.5, filterWarning: 35 };

function createUtilities(random) {
  const noise = amount => (random() * 2 - 1) * amount;
  const round = (value, places = 1) => Number(value.toFixed(places));
  let u;

  function set(item, minute, state, reason) {
    if (item.state !== state || item.reason !== reason) Object.assign(item, { state, reason, since: minute });
  }

  function stepCompressor(minute) {
    const c = u.compressor;
    if (c.off) {
      set(c, minute, 'OFF', 'Switched off');
      Object.assign(c, { current: 0, maintenance: '', oil: Math.max(30, c.oil - 2) });
      u.pressure = Math.max(0, u.pressure - 0.16);
      return;
    }
    if (c.repair > 0 && --c.repair === 0) Object.assign(c, { rise: 0, oil: 78, maintenance: '' });
    if (c.repair > 0) {
      c.oil = Math.max(60, c.oil - 4);
      c.current = 0;
    } else {
      set(c, minute, 'RUNNING', '');
      c.oil = c.rise > 0 ? c.oil + c.rise : c.oil + (76 - c.oil) * 0.2 + noise(0.6);
      c.current = 62 + noise(3);
      c.hours += 1 / 60;
      if (c.oil >= LIMITS.oilTrip) {
        c.repair = 9;
        set(c, minute, 'FAULT', `Oil overheat, ${Math.round(c.oil)} °C`);
      } else if (c.oil >= LIMITS.oilWarning) {
        c.maintenance = `oil ${Math.round(c.oil)} °C, clean the cooler`;
      }
    }
    // The receivers carry the factory for a while when the compressor stops.
    u.pressure = c.current > 0 ? Math.min(7, u.pressure + 0.25) + noise(0.03) : u.pressure - 0.16;
  }

  function stepChiller(minute) {
    const c = u.chiller;
    const target = c.fault > 0 ? 11.2 : 7;
    if (c.fault > 0) c.fault--;
    c.supply += (target - c.supply) * 0.14 + noise(0.05);
    c.returnTemp = c.supply + 5 + noise(0.2);
    c.load = 58 + (c.supply - 7) * 8 + noise(2);
    c.cop = 4.6 - (c.supply - 7) * 0.25 + noise(0.05);
    const warm = c.supply >= LIMITS.supplyWarning;
    set(c, minute, 'RUNNING', warm ? 'Condenser fan slow' : '');
    c.maintenance = warm ? `supply water ${c.supply.toFixed(1)} °C` : '';
  }

  return {
    indoor: () => u.indoor,

    // What the rest of the factory feels: lost gripper vacuum in kPa and warmer spindles in °C.
    vacuumLoss: () => Math.max(0, 7 - u.pressure) * 4,
    spindleOffset: () => Math.max(0, u.chiller.supply - 7) * 0.6,

    // For what-if runs.
    switchOffCompressor() {
      u.compressor.off = true;
    },

    restart() {
      u = {
        occupancy: 1, entries: new Array(8).fill(0), energy: 0, power: 0, pressure: 7, winding: 62,
        voltage: 415, indoor: 22.5, filter: 45.4, loads: [0, 0, 0, 0, 0, 0],
        compressor: {
          state: 'RUNNING', reason: '', since: SHIFT_START, oil: 76, rise: 0, repair: 0, current: 62,
          hours: 8120, maintenance: ''
        },
        chiller: {
          state: 'RUNNING', reason: '', since: SHIFT_START, supply: 7, returnTemp: 12, load: 58, cop: 4.6,
          fault: 0, maintenance: ''
        }
      };
    },

    // "zones" is the power drawn by CNC, assembly, lab, packaging, warehouse and dispatch in kW.
    step(minute, openingMinute, zones) {
      if (minute === openingMinute + 24) u.compressor.rise = 3.2;
      if (minute === openingMinute + 46) u.chiller.fault = 20;
      stepCompressor(minute);
      stepChiller(minute);

      const services = (u.compressor.current > 0 ? 37 + noise(2) : 2) + u.chiller.load * 0.5;
      const [cnc, assembly, lab, packaging, warehouse, dispatch] = zones;
      // Office and lab share a panel, as do packaging and dispatch.
      u.loads = [cnc, assembly, lab + noise(1), packaging + dispatch, warehouse, services];
      u.power = u.loads.reduce((total, kw) => total + kw, 0);
      u.energy += u.power / 60;

      const loadPercent = u.power / POWER_FACTOR / TRANSFORMER_KVA * 100;
      u.winding += (45 + loadPercent * 0.55 - u.winding) * 0.05 + noise(0.2);
      u.voltage = 415 + noise(2.5);
      u.indoor += (22.5 + (u.power - 220) * 0.006 - u.indoor) * 0.08 + noise(0.08);
      u.filter = Math.max(0, u.filter - 0.04);

      if (random() < 0.05) {
        const enter = u.occupancy <= 0 || (u.occupancy < CAPACITY && random() < 0.5);
        u.occupancy += enter ? 1 : -1;
        const hour = Math.floor((minute - SHIFT_START) / 60);
        if (enter && hour < u.entries.length) u.entries[hour]++;
      }
    },

    snapshot() {
      const c = u.compressor;
      const ch = u.chiller;
      return {
        occupancy: u.occupancy, entries: u.entries.slice(), power: round(u.power), energy: round(u.energy),
        budget: ENERGY_BUDGET, panels: u.loads.map(v => round(v)),
        transformer: {
          load: round(u.power / POWER_FACTOR / TRANSFORMER_KVA * 100), rating: TRANSFORMER_KVA,
          winding: round(u.winding), voltage: Math.round(u.voltage), powerFactor: POWER_FACTOR
        },
        compressor: {
          state: c.state, reason: c.reason, since: c.since, current: round(c.current), oil: round(c.oil),
          hours: Math.round(c.hours), maintenance: c.maintenance
        },
        pressure: round(u.pressure, 2), pressureWarning: LIMITS.pressureWarning,
        chiller: {
          state: ch.state, reason: ch.reason, since: ch.since, supply: round(ch.supply),
          returnTemp: round(ch.returnTemp), load: Math.round(ch.load), cop: round(ch.cop, 2),
          maintenance: ch.maintenance
        },
        hvac: { indoor: round(u.indoor), filter: Math.round(u.filter), filterWarning: LIMITS.filterWarning }
      };
    }
  };
}

module.exports = { createUtilities };
