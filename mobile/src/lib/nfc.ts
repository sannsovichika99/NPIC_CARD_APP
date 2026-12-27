/**
 * Reads the chip number (UID) of a student's RFID card with the phone's NFC, for the Scan tab (Check card and Find on PC).
 *
 * Phones only read 13.56 MHz cards (MIFARE, NTAG, DESFire…); 125 kHz cards (EM4100) are not seen at all, and iPhones do
 * not see MIFARE Classic. The UID comes back as hex bytes ("C03CBCA5"); Card Studio on the PC turns it into the number
 * its USB reader typed (e.g. 3225205925) before searching.
 *
 * The native module only exists in a development / EAS build: in Expo Go and on the web every function here says NFC
 * is unsupported instead of failing.
 */
import { useCallback, useEffect, useRef, useState } from 'react';
import { Platform } from 'react-native';

type NfcModule = typeof import('react-native-nfc-manager');

let loaded: NfcModule | null | undefined;
let started: Promise<boolean> | null = null;

function nfcModule(): NfcModule | null {
  if (loaded !== undefined) return loaded;
  if (Platform.OS === 'web') return (loaded = null);
  try {
    // eslint-disable-next-line @typescript-eslint/no-require-imports
    loaded = require('react-native-nfc-manager') as NfcModule;
  } catch {
    loaded = null;
  }
  return loaded;
}

/** Starts the NFC manager once; false when this phone (or this build of the app) has no NFC. */
function start(): Promise<boolean> {
  if (started) return started;
  const m = nfcModule();
  started = (async () => {
    if (!m) return false;
    try {
      if (!(await m.default.isSupported())) return false;
      await m.default.start();
      return true;
    } catch {
      return false;
    }
  })();
  return started;
}

export type NfcState = 'checking' | 'unsupported' | 'off' | 'ready';

/** Whether NFC can be used now: unsupported (no NFC / Expo Go), off (turned off in the phone settings) or ready. */
export async function nfcState(): Promise<NfcState> {
  if (!(await start())) return 'unsupported';
  try {
    return (await nfcModule()!.default.isEnabled()) ? 'ready' : 'off';
  } catch {
    return 'off';
  }
}

/**
 * Waits for a card to be held to the phone and returns its UID as upper-case hex, or null when the wait was cancelled
 * (stopNfc) or the card had no UID. On iPhone this shows the system NFC sheet with `alertMessage`.
 */
export async function readCardUid(alertMessage: string): Promise<string | null> {
  if (!(await start())) return null;
  const { default: manager, NfcTech } = nfcModule()!;
  const techs =
    Platform.OS === 'ios'
      ? [NfcTech.MifareIOS, NfcTech.Iso15693IOS]
      : [NfcTech.NfcA, NfcTech.NfcB, NfcTech.NfcF, NfcTech.NfcV, NfcTech.IsoDep];
  try {
    await manager.requestTechnology(techs, { alertMessage });
    const tag = await manager.getTag();
    const id = (tag?.id ?? '').replace(/[^0-9a-f]/gi, '').toUpperCase();
    return id || null;
  } finally {
    await manager.cancelTechnologyRequest().catch(() => {});
  }
}

/** Ends a wait of readCardUid (leaving the screen, a result shown…). */
export async function stopNfc() {
  const m = nfcModule();
  if (!m || !started || !(await started)) return;
  await m.default.cancelTechnologyRequest().catch(() => {});
}

/**
 * NFC for one screen. On Android, while `listening` is true, every card held to the phone is reported to `onUid`
 * (one card per wait: set `listening` false while it is looked up). When `onUid` returns false the card was not taken (e.g.
 * the one already shown, still at the phone) and the wait goes on. iPhone needs a tap on a button: call `readOnce`.
 */
export function useNfcCardReader(listening: boolean, alertMessage: string, onUid: (uid: string) => boolean) {
  const [state, setState] = useState<NfcState>('checking');
  const handler = useRef(onUid);
  useEffect(() => {
    handler.current = onUid; // the latest callback, without restarting the NFC wait on every render
  });

  const refresh = useCallback(() => {
    void nfcState().then(setState);
  }, []);

  useEffect(refresh, [refresh]);

  // Android: keep a wait open while listening, so a card can simply be held to the phone.
  useEffect(() => {
    if (Platform.OS !== 'android' || !listening || state !== 'ready') return;
    let stopped = false;
    void (async () => {
      while (!stopped) {
        let wait = 400;
        try {
          const uid = await readCardUid(alertMessage);
          if (stopped) return;
          // Taken: the caller stops listening while the card is looked up, then starts again.
          if (uid && handler.current(uid)) return;
          if (uid) wait = 1000; // the same card is still there: Android may beep at every read
        } catch {
          if (stopped) return;
          // NFC turned off, or the card was pulled away too fast: check again, then wait a little before retrying.
          const now = await nfcState();
          if (now !== 'ready') {
            setState(now);
            return;
          }
        }
        await new Promise((r) => setTimeout(r, wait));
      }
    })();
    return () => {
      stopped = true;
      void stopNfc();
    };
  }, [listening, state, alertMessage]);

  const readOnce = useCallback(async () => {
    try {
      const uid = await readCardUid(alertMessage);
      if (uid) handler.current(uid);
    } catch {
      /* closed by the person, or timed out */
    }
  }, [alertMessage]);

  return { state, refresh, readOnce };
}
