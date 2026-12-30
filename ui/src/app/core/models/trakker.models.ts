export type WeightUnit = 'lbs' | 'kg';
export type ExerciseCategory = 'strength' | 'core' | 'cardio' | 'mobility';
export type TrackingType = 'weight_reps' | 'bodyweight_reps' | 'duration' | 'distance_duration';
export type SessionStatus = 'in_progress' | 'completed' | 'discarded';

export interface UserDto {
  id: string;
  email: string;
  displayName: string;
  preferredUnit: WeightUnit;
  createdAt: string;
}

export interface AuthResponse {
  token: string;
  user: UserDto;
  isNewUser: boolean;
}

export interface ExerciseDto {
  id: string;
  createdBy: string | null;
  name: string;
  category: ExerciseCategory;
  muscleGroup: string | null;
  trackingType: TrackingType;
  defaultRestSec: number | null;
  isCustom: boolean;
}

export interface CreateExerciseRequest {
  name: string;
  category: ExerciseCategory;
  muscleGroup: string | null;
  trackingType: TrackingType;
  defaultRestSec: number | null;
}

export interface RoutineExerciseDto {
  id: string;
  exerciseId: string;
  exerciseName: string;
  category: ExerciseCategory;
  muscleGroup: string | null;
  trackingType: TrackingType;
  defaultRestSec: number | null;
  sortOrder: number;
  targetSets: number;
  targetReps: number | null;
  targetWeight: number | null;
  targetSec: number | null;
  notes: string | null;
}

export interface RoutineDto {
  id: string;
  name: string;
  notes: string | null;
  isArchived: boolean;
  createdAt: string;
  updatedAt: string;
  exercises: RoutineExerciseDto[];
}

export interface UpsertRoutineExerciseRequest {
  exerciseId: string;
  targetSets: number;
  targetReps: number | null;
  targetWeight: number | null;
  targetSec: number | null;
  notes: string | null;
}

export interface UpsertRoutineRequest {
  name: string;
  notes: string | null;
  exercises: UpsertRoutineExerciseRequest[];
}

export interface ExerciseSetDto {
  id: string;
  setNumber: number;
  reps: number | null;
  weight: number | null;
  durationSeconds: number | null;
  rpe: number | null;
  isWarmup: boolean;
  isCompleted: boolean;
  completedAt: string | null;
}

export interface SessionExerciseDto {
  id: string;
  exerciseId: string;
  exerciseName: string;
  category: ExerciseCategory;
  muscleGroup: string | null;
  trackingType: TrackingType;
  defaultRestSec: number | null;
  sortOrder: number;
  addedOnTheFly: boolean;
  notes: string | null;
  sets: ExerciseSetDto[];
}

export interface WorkoutSessionSummaryDto {
  id: string;
  routineId: string | null;
  title: string;
  source: 'manual' | 'strava';
  activityType: string;
  status: SessionStatus;
  startedAt: string;
  completedAt: string | null;
  durationSeconds: number | null;
  distanceMeters: number | null;
  elevationGainM: number | null;
  notes: string | null;
  exerciseCount: number;
  completedSetCount: number;
  totalVolume: number;
}

export interface WorkoutSessionDetailDto {
  id: string;
  routineId: string | null;
  title: string;
  source: 'manual' | 'strava';
  activityType: string;
  status: SessionStatus;
  startedAt: string;
  completedAt: string | null;
  durationSeconds: number | null;
  distanceMeters: number | null;
  elevationGainM: number | null;
  externalActivityId: string | null;
  notes: string | null;
  exercises: SessionExerciseDto[];
}

export interface CoachChatMessageDto {
  role: 'user' | 'model';
  content: string;
}

export interface CoachChatRequest {
  message: string;
  history?: CoachChatMessageDto[];
}

export interface ProposedRoutineExerciseDto {
  exerciseId: string;
  exerciseName: string;
  trackingType: TrackingType;
  targetSets: number;
  targetReps: number | null;
  targetWeight: number | null;
  targetSec: number | null;
  notes: string | null;
}

export interface ProposedRoutineDto {
  name: string;
  notes: string | null;
  exercises: ProposedRoutineExerciseDto[];
}

export interface CoachChatResponse {
  reply: string;
  proposedRoutine: ProposedRoutineDto | null;
}

export interface CoachRecommendationResponse {
  date: string;
  summary: string;
  suggestedRoutineId: string | null;
  suggestedRoutineName: string | null;
  fromCache: boolean;
  generatedAt: string;
}
