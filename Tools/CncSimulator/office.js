// Office and administration: who is in (as counts only), the meeting room, reception, the records
// cabinets and the comfort of the rooms. Temperature follows the rooftop air handling.
'use strict';

const SHIFT_START = 14 * 60;
const CAPACITY = 30;
const DESKS = 10;

// Example limits for the simulation: carbon dioxide in ppm.
const LIMITS = { co2Warning: 1000, visitorWarning: 4 };

const MEETINGS = [
  { at: 14 * 60, minutes: 30, title: 'Shift handover', people: 4 },
  { at: 15 * 60 + 30, minutes: 45, title: 'Safety review', people: 5 },
  { at: 17 * 60 + 12, minutes: 40, title: 'Production review', people: 9 },
  { at: 19 * 60, minutes: 30, title: 'Supplier call', people: 3 },
  { at: 21 * 60 + 30, minutes: 30, title: 'Shift close', people: 4 }
];

function createOffice(random) {
  const noise = amount => (random() * 2 - 1) * amount;
  let o;

  return {
    power: () => o.power,

    restart() {
      o = {
        entries: new Array(8).fill(0), desks: [1, 1, 1, 0, 1, 1, 0, 1, 0, 0], visitors: 0, signedIn: 6, wait: 0,
        co2: 560, temperature: 22.5, boost: false, power: 9, meeting: null,
        cabinet: { open: false, opens: 7, lastOpened: SHIFT_START, since: SHIFT_START }
      };
    },

    // "indoor" is the air temperature the rooftop units are delivering.
    step(minute, openingMinute, indoor) {
      o.meeting = MEETINGS.find(m => minute >= m.at && minute < m.at + m.minutes) || null;
      const inMeeting = o.meeting ? o.meeting.people : 0;

      // People come and go from their desks, and fewer stay as the evening goes on.
      if (random() < 0.2) {
        const desk = Math.floor(random() * DESKS);
        o.desks[desk] = random() < (minute < 18 * 60 ? 0.65 : 0.4) ? 1 : 0;
      }

      if (minute === openingMinute + 12) {
        o.visitors += 6;
        o.signedIn += 6;
      }
      if (o.visitors === 0 && random() < 0.03) {
        o.visitors = 1;
        o.signedIn++;
      }
      if (o.visitors > 0) {
        o.wait++;
        if (random() < 0.3) o.visitors--;
      } else {
        o.wait = 0;
      }

      if (minute === openingMinute + 20) {
        Object.assign(o.cabinet, { open: true, lastOpened: minute, since: minute });
        o.cabinet.opens++;
      }
      if (minute === openingMinute + 38) o.cabinet.open = false;
      else if (!o.cabinet.open && random() < 0.04) {
        o.cabinet.opens++;
        o.cabinet.lastOpened = minute;
      }

      if (o.co2 > LIMITS.co2Warning + 80) o.boost = true;
      if (!o.meeting) o.boost = false;
      const ventilation = o.boost ? 0.2 : 0.08;
      o.co2 += inMeeting * 9 - (o.co2 - 520) * ventilation + noise(6);
      o.temperature += (indoor + inMeeting * 0.12 - o.temperature) * 0.1 + noise(0.04);

      const used = o.desks.reduce((a, b) => a + b, 0);
      o.power = 6 + used * 0.3 + (o.meeting ? 1.2 : 0) + (o.boost ? 2.5 : 0);

      const hour = Math.floor((minute - SHIFT_START) / 60);
      if (random() < 0.12 && hour < o.entries.length) o.entries[hour]++;
    },

    snapshot(minute) {
      const used = o.desks.reduce((a, b) => a + b, 0);
      const people = used + (o.meeting ? o.meeting.people : 0) + o.visitors;
      const next = MEETINGS.find(m => m.at > minute);
      return {
        occupancy: people, capacity: CAPACITY, entries: o.entries.slice(), desks: o.desks.slice(),
        visitors: o.visitors, visitorWarning: LIMITS.visitorWarning, signedIn: o.signedIn, waitMinutes: o.wait,
        temperature: Number(o.temperature.toFixed(1)), co2: Math.round(o.co2), co2Warning: LIMITS.co2Warning,
        lighting: Math.round(480 + noise(8)), boost: o.boost, power: Number(o.power.toFixed(1)),
        meeting: {
          busy: !!o.meeting, title: o.meeting ? o.meeting.title : '', people: o.meeting ? o.meeting.people : 0,
          until: o.meeting ? o.meeting.at + o.meeting.minutes : 0,
          nextTitle: next ? next.title : '', nextAt: next ? next.at : 0
        },
        cabinet: {
          open: o.cabinet.open, opens: o.cabinet.opens, lastOpened: o.cabinet.lastOpened,
          minutesOpen: o.cabinet.open ? minute - o.cabinet.since : 0
        }
      };
    }
  };
}

module.exports = { createOffice };
