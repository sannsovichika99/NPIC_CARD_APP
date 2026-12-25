import { Image, ImageSource } from 'expo-image';
import { StyleSheet, View } from 'react-native';
import { useTheme } from '@/lib/theme';

/** One side of a card as Card Studio draws it, lying on a tinted mat. */
export function CardPreview({ source, label }: { source: ImageSource; label: string }) {
  const t = useTheme();
  return (
    <View style={[styles.mat, { backgroundColor: t.surfaceAlt }]}>
      <Image
        source={source}
        style={[styles.card, { backgroundColor: t.surface }]}
        contentFit="contain"
        transition={150}
        accessibilityLabel={label}
      />
    </View>
  );
}

const styles = StyleSheet.create({
  mat: { borderRadius: 20, padding: 14 },
  card: { width: '100%', aspectRatio: 84.6 / 54, borderRadius: 10 },
});
