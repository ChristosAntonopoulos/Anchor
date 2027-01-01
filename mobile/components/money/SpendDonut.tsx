import { View, Text, StyleSheet } from 'react-native';
import Svg, { Circle, G } from 'react-native-svg';
import { colors, spacing, typography, borderRadius } from '../../constants/designTokens';
import { formatMoney } from '../../utils/walletSpend';
import type { EnvelopeCategory } from '../../types';

interface SpendDonutProps {
  envelopes: EnvelopeCategory[];
}

export function SpendDonut({ envelopes }: SpendDonutProps) {
  const slices = envelopes.filter((envelope) => envelope.spent > 0);
  const total = slices.reduce((sum, envelope) => sum + envelope.spent, 0);
  const size = 168;
  const stroke = 22;
  const radius = (size - stroke) / 2;
  const circumference = 2 * Math.PI * radius;
  let offset = 0;

  return (
    <View style={styles.container}>
      <Text style={styles.title}>Spend by category</Text>
      {total <= 0 ? (
        <Text style={styles.empty}>Categorised spend will show here.</Text>
      ) : (
        <View style={styles.row}>
          <Svg width={size} height={size}>
            <G rotation={-90} origin={`${size / 2}, ${size / 2}`}>
              <Circle
                cx={size / 2}
                cy={size / 2}
                r={radius}
                stroke={colors.surfaceRaised}
                strokeWidth={stroke}
                fill="none"
              />
              {slices.map((slice) => {
                const length = (slice.spent / total) * circumference;
                const circle = (
                  <Circle
                    key={slice.categoryId}
                    cx={size / 2}
                    cy={size / 2}
                    r={radius}
                    stroke={slice.color}
                    strokeWidth={stroke}
                    fill="none"
                    strokeDasharray={`${length} ${circumference - length}`}
                    strokeDashoffset={-offset}
                    strokeLinecap="butt"
                  />
                );
                offset += length;
                return circle;
              })}
            </G>
          </Svg>
          <View style={styles.legend}>
            {slices.slice(0, 6).map((slice) => (
              <View key={slice.categoryId} style={styles.legendRow}>
                <View style={[styles.dot, { backgroundColor: slice.color }]} />
                <Text style={styles.legendText} numberOfLines={1}>
                  {slice.name} {formatMoney(slice.spent)}
                </Text>
              </View>
            ))}
          </View>
        </View>
      )}
    </View>
  );
}

const styles = StyleSheet.create({
  container: {
    marginHorizontal: spacing.l,
    marginBottom: spacing.l,
    padding: spacing.m,
    borderRadius: borderRadius.medium,
    backgroundColor: colors.surface,
    borderWidth: 1,
    borderColor: colors.border,
  },
  title: {
    color: colors.textPrimary,
    fontSize: typography.fontSize.body,
    fontWeight: typography.fontWeight.semibold,
    marginBottom: spacing.m,
  },
  empty: {
    color: colors.textSecondary,
    fontSize: typography.fontSize.body,
  },
  row: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing.m,
  },
  legend: {
    flex: 1,
    gap: spacing.xs,
  },
  legendRow: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing.s,
  },
  dot: {
    width: 8,
    height: 8,
    borderRadius: 4,
  },
  legendText: {
    flex: 1,
    color: colors.textSecondary,
    fontSize: typography.fontSize.caption,
  },
});
