// Polling periodico via chrome.alarms: MAI setInterval, perché il service worker MV3
// viene terminato e riavviato spesso e perderebbe un timer in memoria.
import browser from "webextension-polyfill";
import { runSyncCycle } from "../sync/syncEngine";

const ALARM_NAME = "acbooksync-poll";

export async function recreatePollAlarm(intervalMinutes: number): Promise<void> {
  await browser.alarms.clear(ALARM_NAME);
  await browser.alarms.create(ALARM_NAME, { periodInMinutes: Math.max(1, intervalMinutes) });
}

export function registerAlarmListener(): void {
  browser.alarms.onAlarm.addListener((alarm) => {
    if (alarm.name === ALARM_NAME) {
      void runSyncCycle("alarm");
    }
  });
}
