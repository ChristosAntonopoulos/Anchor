import { Stack } from 'expo-router';
import { colors, typography } from '../../constants/designTokens';

export default function MoreLayout() {
  return (
    <Stack
      screenOptions={{
        headerShown: true,
        headerStyle: {
          backgroundColor: colors.surface,
        },
        headerTintColor: colors.textPrimary,
        headerTitleStyle: {
          fontWeight: typography.fontWeight.semibold,
        },
        headerShadowVisible: false,
      }}
    >
      <Stack.Screen
        name="money"
        options={{
          title: 'Money',
        }}
      />
      <Stack.Screen
        name="money-rules"
        options={{
          title: 'Merchant rules',
        }}
      />
      <Stack.Screen
        name="deadlines"
        options={{
          title: 'Deadlines',
        }}
      />
      <Stack.Screen
        name="weekly-review"
        options={{
          title: 'Weekly Review',
        }}
      />
      <Stack.Screen
        name="notes"
        options={{
          title: 'Notes',
        }}
      />
      <Stack.Screen
        name="notes/[id]"
        options={{
          title: 'Note',
        }}
      />
      <Stack.Screen
        name="settings"
        options={{
          title: 'Settings',
        }}
      />
      <Stack.Screen
        name="motivation"
        options={{
          title: 'Motivation',
        }}
      />
      <Stack.Screen
        name="gym"
        options={{
          title: 'Gym',
        }}
      />
      <Stack.Screen
        name="prep-items"
        options={{
          title: 'Prep for tomorrow',
        }}
      />
      <Stack.Screen
        name="distraction-guard"
        options={{
          title: 'Distraction Guard',
        }}
      />
      <Stack.Screen
        name="distraction-guard-insights"
        options={{
          title: 'Guard Insights',
        }}
      />
      <Stack.Screen
        name="phone-lock"
        options={{
          title: 'Phone Lock',
        }}
      />
      <Stack.Screen
        name="meals"
        options={{
          headerShown: false,
        }}
      />
      <Stack.Screen
        name="meals/index"
        options={{
          headerShown: false,
        }}
      />
      <Stack.Screen
        name="meals/preferences"
        options={{
          headerShown: false,
        }}
      />
      <Stack.Screen
        name="meals/add-item"
        options={{
          headerShown: false,
        }}
      />
      <Stack.Screen
        name="meals/plan"
        options={{
          headerShown: false,
        }}
      />
      <Stack.Screen
        name="meals/tonight"
        options={{
          headerShown: false,
        }}
      />
      <Stack.Screen
        name="meals/slot/[id]"
        options={{
          headerShown: false,
        }}
      />
      <Stack.Screen
        name="meals/cook/[slotId]"
        options={{
          headerShown: false,
        }}
      />
      <Stack.Screen
        name="meals/change/[slotId]"
        options={{
          headerShown: false,
        }}
      />
      <Stack.Screen
        name="notifications"
        options={{
          title: 'Inbox',
        }}
      />
      <Stack.Screen
        name="notifications/[id]"
        options={{
          title: 'Notification Details',
        }}
      />
      <Stack.Screen
        name="notifications/insights"
        options={{
          title: 'Notification Insights',
        }}
      />
      <Stack.Screen
        name="notifications/settings"
        options={{
          title: 'Notification Settings',
        }}
      />
    </Stack>
  );
}
