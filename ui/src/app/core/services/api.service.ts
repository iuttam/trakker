import { Injectable, inject, signal } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable, catchError, of, tap } from 'rxjs';
import { environment } from '../../../environments/environment';
import {
  CoachChatRequest,
  CoachChatResponse,
  CoachRecommendationResponse,
  CreateExerciseRequest,
  ExerciseDto,
  ExerciseSetDto,
  RoutineDto,
  SessionExerciseDto,
  UpsertRoutineRequest,
  WorkoutSessionDetailDto,
  WorkoutSessionSummaryDto
} from '../models/trakker.models';

@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = environment.apiUrl;

  readonly activeSession = signal<WorkoutSessionDetailDto | null>(null);

  refreshActiveSession(): Observable<WorkoutSessionDetailDto | null> {
    return this.http.get<WorkoutSessionDetailDto | null>(`${this.baseUrl}/api/sessions/active`).pipe(
      tap((session) => this.activeSession.set(session)),
      catchError(() => {
        this.activeSession.set(null);
        return of(null);
      })
    );
  }

  // Exercises
  listExercises(filters?: { category?: string; trackingType?: string; q?: string }): Observable<ExerciseDto[]> {
    let params = new HttpParams();
    if (filters?.category) params = params.set('category', filters.category);
    if (filters?.trackingType) params = params.set('trackingType', filters.trackingType);
    if (filters?.q) params = params.set('q', filters.q);
    return this.http.get<ExerciseDto[]>(`${this.baseUrl}/api/exercises`, { params });
  }

  createExercise(request: CreateExerciseRequest): Observable<ExerciseDto> {
    return this.http.post<ExerciseDto>(`${this.baseUrl}/api/exercises`, request);
  }

  deleteExercise(id: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/api/exercises/${id}`);
  }

  // Routines
  listRoutines(includeArchived = false): Observable<RoutineDto[]> {
    return this.http.get<RoutineDto[]>(`${this.baseUrl}/api/routines`, {
      params: { includeArchived }
    });
  }

  getRoutine(id: string): Observable<RoutineDto> {
    return this.http.get<RoutineDto>(`${this.baseUrl}/api/routines/${id}`);
  }

  createRoutine(request: UpsertRoutineRequest): Observable<RoutineDto> {
    return this.http.post<RoutineDto>(`${this.baseUrl}/api/routines`, request);
  }

  updateRoutine(id: string, request: UpsertRoutineRequest): Observable<RoutineDto> {
    return this.http.put<RoutineDto>(`${this.baseUrl}/api/routines/${id}`, request);
  }

  deleteRoutine(id: string, hard = false): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/api/routines/${id}`, {
      params: { hard }
    });
  }

  // Workout Sessions
  listSessions(status = 'completed', limit = 25, offset = 0): Observable<WorkoutSessionSummaryDto[]> {
    return this.http.get<WorkoutSessionSummaryDto[]>(`${this.baseUrl}/api/sessions`, {
      params: { status, limit, offset }
    });
  }

  getSession(id: string): Observable<WorkoutSessionDetailDto> {
    return this.http.get<WorkoutSessionDetailDto>(`${this.baseUrl}/api/sessions/${id}`);
  }

  startSession(payload: { routineId?: string; title?: string; activityType?: string } = {}): Observable<WorkoutSessionDetailDto> {
    return this.http.post<WorkoutSessionDetailDto>(`${this.baseUrl}/api/sessions/start`, payload).pipe(
      tap((session) => this.activeSession.set(session))
    );
  }

  addSessionExercise(
    sessionId: string,
    payload: { exerciseId: string; initialSets?: number; notes?: string }
  ): Observable<SessionExerciseDto> {
    return this.http.post<SessionExerciseDto>(`${this.baseUrl}/api/sessions/${sessionId}/exercises`, payload);
  }

  removeSessionExercise(sessionId: string, sessionExerciseId: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/api/sessions/${sessionId}/exercises/${sessionExerciseId}`);
  }

  addSet(
    sessionId: string,
    sessionExerciseId: string,
    payload: { reps?: number | null; weight?: number | null; durationSeconds?: number | null; isWarmup?: boolean } = {}
  ): Observable<ExerciseSetDto> {
    return this.http.post<ExerciseSetDto>(
      `${this.baseUrl}/api/sessions/${sessionId}/exercises/${sessionExerciseId}/sets`,
      payload
    );
  }

  updateSet(
    sessionId: string,
    setId: string,
    payload: {
      reps: number | null;
      weight: number | null;
      durationSeconds: number | null;
      rpe: number | null;
      isWarmup: boolean;
      isCompleted: boolean;
    }
  ): Observable<ExerciseSetDto> {
    return this.http.put<ExerciseSetDto>(`${this.baseUrl}/api/sessions/${sessionId}/sets/${setId}`, payload);
  }

  deleteSet(sessionId: string, setId: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/api/sessions/${sessionId}/sets/${setId}`);
  }

  finishSession(
    sessionId: string,
    payload: { title?: string; notes?: string; durationSeconds?: number } = {}
  ): Observable<WorkoutSessionDetailDto> {
    return this.http.post<WorkoutSessionDetailDto>(`${this.baseUrl}/api/sessions/${sessionId}/finish`, payload).pipe(
      tap(() => this.activeSession.set(null))
    );
  }

  discardSession(sessionId: string): Observable<void> {
    return this.http.post<void>(`${this.baseUrl}/api/sessions/${sessionId}/discard`, {}).pipe(
      tap(() => this.activeSession.set(null))
    );
  }

  // AI Coach
  coachChat(request: CoachChatRequest): Observable<CoachChatResponse> {
    return this.http.post<CoachChatResponse>(`${this.baseUrl}/api/coach/chat`, request);
  }

  getCoachRecommendation(refresh = false): Observable<CoachRecommendationResponse> {
    return this.http.get<CoachRecommendationResponse>(`${this.baseUrl}/api/coach/recommendation`, {
      params: { refresh }
    });
  }
}
