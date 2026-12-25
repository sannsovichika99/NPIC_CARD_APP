import { StyleSheet, View } from 'react-native';
import { Button } from '@/components/ui';
import { useT } from '@/lib/i18n';

export type CardSide = 'front' | 'back';

/** Card backs printed per tap on the Print Back screen: one tray load. */
export const BACK_COPIES = 2;

/**
 * Print Front and Print Back side by side, so either side prints with one tap whatever the preview shows.
 * The side shown in the preview is the filled button; while one side is being sent, the other is disabled.
 */
export function PrintButtons({
  side,
  printing,
  disabled,
  onPrint,
}: {
  /** Side shown in the card preview. */
  side: CardSide;
  /** Side being sent to the PC, else null. */
  printing: CardSide | null;
  disabled?: boolean;
  onPrint: (side: CardSide) => void;
}) {
  const tr = useT();
  return (
    <View style={styles.row}>
      {(['front', 'back'] as const).map((s) => (
        <Button
          key={s}
          title={tr.student.print(s === 'front' ? tr.common.front : tr.common.back_side)}
          icon="print-outline"
          kind={side === s ? 'primary' : 'secondary'}
          onPress={() => onPrint(s)}
          busy={printing === s}
          disabled={disabled || (printing !== null && printing !== s)}
          style={styles.button}
        />
      ))}
    </View>
  );
}

const styles = StyleSheet.create({
  row: { flexDirection: 'row', gap: 10 },
  button: { flex: 1, paddingHorizontal: 10 },
});
