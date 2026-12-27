/**
 * Auto scan of the Scan tab: the camera keeps reading while a result is shown, and only a changed card is scanned.
 */

/** A code out of view this long counts as a new scan when it comes back. */
const GONE_MS = 3000;

/** Codes reported by the camera, and when each was last reported or (while a result is shown) last in view. */
export type SeenCodes = Map<string, number>;

/**
 * Whether a code the camera sees now is to be reported. A code is seen in many frames, and a card may have two codes (QR
 * and barcode): each is reported once for as long as it stays in view.
 * `isCurrent` is given while a card is looked up or its result is shown: true for a code of that same card.
 */
export function isNewScan(
  seen: SeenCodes,
  data: string,
  now: number,
  { paused, isCurrent }: { paused?: boolean; isCurrent?: (data: string) => boolean },
): boolean {
  const last = seen.get(data);
  const recent = last !== undefined && now - last < GONE_MS;
  if (recent && isCurrent) seen.set(data, now); // still in view behind the result
  if (paused || recent || isCurrent?.(data)) return false;
  seen.set(data, now);
  return true;
}

/** `code` is the code just looked up, or holds the NPIC-ID of the student shown (another code on the same card). */
export function isSameCard(code: string, current: string, studentId?: string): boolean {
  const text = code.trim().toUpperCase();
  if (text === current.trim().toUpperCase()) return true;
  const id = (studentId ?? '').trim().toUpperCase();
  if (!id) return false;
  if (text === id) return true;
  if (id.length < 4) return false; // as on the PC: a short ID is only taken alone, not inside a link
  for (let at = text.indexOf(id); at >= 0; at = text.indexOf(id, at + 1)) {
    if (!isLetterOrDigit(text[at - 1]) && !isLetterOrDigit(text[at + id.length])) return true;
  }
  return false;
}

function isLetterOrDigit(c: string | undefined) {
  return c !== undefined && /[A-Z0-9]/.test(c);
}
