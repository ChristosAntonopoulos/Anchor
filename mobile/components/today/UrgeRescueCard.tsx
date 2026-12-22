import { Pressable, StyleSheet, Text, View } from 'react-native';
import { useRouter } from 'expo-router';
import { colors, spacing, borderRadius } from '../../constants/designTokens';

export function UrgeRescueCard() {
  const router = useRouter();

  return (
    <Pressable
      onPress={() => router.push('/urge-rescue?source=home' as never)}
      style={styles.card}
      accessibilityRole="button"
      accessibilityLabel="Open Urge Rescue"
    >
      <View style={styles.copy}>
        <Text style={styles.kicker}>One tap</Text>
        <Text style={styles.title}>Urge Rescue</Text>
        <Text style={styles.body}>180 seconds. Breathe. Watch a clip. Mark it passed.</Text>
      </View>
      <Text style={styles.cta}>Start</Text>
    </Pressable>
  );
}

const styles = StyleSheet.create({
  card: {
    marginHorizontal: spacing.m,
    marginBottom: spacing.m,
    padding: spacing.m,
    borderRadius: borderRadius.large,
    backgroundColor: colors.dangerContainer,
    borderWidth: 1,
    borderColor: colors.danger,
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing.m,
  },
  copy: { flex: 1 },
  kicker: {
    color: colors.danger,
    fontSize: 12,
    fontWeight: '700',
    letterSpacing: 0.6,
    textTransform: 'uppercase',
  },
  title: {
    color: colors.textPrimary,
    fontSize: 22,
    fontWeight: '700',
    marginTop: 2,
  },
  body: {
    color: colors.textSecondary,
    fontSize: 14,
    marginTop: 4,
  },
  cta: {
    color: colors.onPrimary,
    backgroundColor: colors.danger,
    overflow: 'hidden',
    paddingHorizontal: 14,
    paddingVertical: 10,
    borderRadius: 12,
    fontWeight: '700',
    fontSize: 15,
  },
});
