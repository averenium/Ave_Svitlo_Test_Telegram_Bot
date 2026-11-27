// Відповіді /api/dashboard (див. AVE.ElectricityBot/Services/Dashboard/DashboardModels.cs).
// Час — UTC ISO-рядки, дати — київські "YYYY-MM-DD". Слоти: 48 по 30 хв від dayStartUtc.

export interface Group {
  id: number;
  dsoId: number;
  name: string;
}

export interface EventSource {
  source: 'Yasno' | 'Channel' | 'Fact';
  kind: 'Start' | 'End';
  detectedAt: string;
  channel: string | null;
  messageId: number | null;
  excerpt: string | null;
}

export interface OutageEvent {
  id: number;
  dsoId: number;
  groupId: number | null;
  startedAt: string;
  endedAt: string | null;
  confidence: 'Probable' | 'Confirmed';
  endReason: string | null;
  sources: EventSource[];
}

export interface NowGroup {
  groupId: number;
  name: string;
  plannedOff: boolean | null;
  emergency: boolean;
  points: number;
  off: number;
  on: number;
  unknown: number;
  mismatch: boolean;
}

export interface NowResponse {
  dsoId: number;
  observedAt: string | null;
  points: number;
  pointsOff: number;
  pointsOn: number;
  pointsUnknown: number;
  plannedOffGroups: number;
  mismatches: number;
  groups: NowGroup[];
  activeEvents: OutageEvent[];
}

export type LightStatus = 'On' | 'Off' | 'Unknown';

export interface Interval {
  from: string;
  to: string;
  status: LightStatus;
}

export interface DayPoint {
  channelId: string;
  address: string;
  street: string | null;
  subscribers: number | null;
  intervals: Interval[];
}

export interface DayResponse {
  groupId: number;
  name: string;
  dsoId: number;
  date: string;
  dayStartUtc: string;
  slotMinutes: number;
  hasPlan: boolean;
  plannedOff: boolean[];
  emergency: boolean[];
  factOff: (boolean | null)[];
  factShare: (number | null)[];
  scheduleChanges: string[];
  points: DayPoint[];
  events: OutageEvent[];
}

export interface Quarter {
  planHours: number;
  factHours: number;
  emergencyFactHours: number;
  emergency: boolean;
  factKnownHours: number;
  /** Години зі світлом за графіком (графік діє, без екстрених) і фактично */
  planLightHours: number;
  factLightHours: number;
}

export interface CompareDay {
  date: string;
  hasPlan: boolean;
  scheduleChanges: number;
  quarters: Quarter[];
}

export interface CompareGroup {
  groupId: number;
  name: string;
  dsoId: number;
  points: number;
  days: CompareDay[];
  totals: {
    planHours: number;
    factHours: number;
    emergencyFactHours: number;
    scheduleChanges: number;
    daysWithPlan: number;
    factKnownHours: number;
    planLightHours: number;
    factLightHours: number;
  };
  byQuarter: {
    range: string;
    planHours: number;
    factHours: number;
    emergencyFactHours: number;
    factKnownHours: number;
    planLightHours: number;
    factLightHours: number;
  }[];
}

export interface CompareResponse {
  from: string;
  to: string;
  groups: CompareGroup[];
}
