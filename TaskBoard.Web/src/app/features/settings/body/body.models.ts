export type Sex = 'Male' | 'Female';
export type FitnessGoal = 'GainMuscle' | 'Maintain' | 'LoseFat';

export interface UserProfile {
  sex: Sex | null;
  birthDate: string | null;
  heightCm: number | null;
  /** 1 = sedentario ... 5 = muy activo. */
  activityLevel: number | null;
  goal: FitnessGoal | null;
}

export interface SaveMeasurementRequest {
  date: string;
  weightKg: number;
  waistCm: number | null;
  neckCm: number | null;
  hipCm: number | null;
  bodyFatPct: number | null;
  notes: string | null;
}

export interface BodyMeasurement extends SaveMeasurementRequest {
  id: number;
}

export interface WeightPoint {
  date: string;
  weightKg: number;
  average7: number;
}

export interface BodySummary {
  weightKg: number | null;
  weightDate: string | null;
  weightChangeKg: number | null;
  weightChangeSince: string | null;
  bmi: number | null;
  bodyFatPct: number | null;
  bodyFatSource: 'Scale' | 'Navy' | null;
  bodyFatDate: string | null;
  leanMassKg: number | null;
  ffmi: number | null;
  age: number | null;
  restingKcal: number | null;
  maintenanceKcal: number | null;
  weightTrend: WeightPoint[];
}
