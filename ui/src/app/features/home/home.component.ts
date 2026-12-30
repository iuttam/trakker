import { Component, OnInit, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import {
  CoachRecommendationResponse,
  RoutineDto,
  WorkoutSessionSummaryDto
} from '../../core/models/trakker.models';
import { ApiService } from '../../core/services/api.service';
import { AuthService } from '../../core/services/auth.service';
import { formatDateTime, formatDistance, formatDuration } from '../../core/utils/format';

@Component({
  selector: 'app-home',
  standalone: true,
  imports: [RouterLink],
  template: `
    <div class="page">
      <div class="page-header">
        <div>
          <h1 class="page-title">Welcome back{{ auth.currentUser()?.displayName ? ', ' + auth.currentUser()?.displayName : '' }}</h1>
          <p class="page-subtitle">Start a routine or review your recent training feed.</p>
        </div>
        <button type="button" class="btn btn-primary" [disabled]="starting()" (click)="startEmpty()">
          + Quick Workout
        </button>
      </div>

      @if (error()) {
        <div class="error-banner">{{ error() }}</div>
      }

      <section class="section">
        <div class="card coach-card">
          <div class="coach-card-head">
            <div class="coach-title">✨ Today's Coach Recommendation</div>
            <button
              type="button"
              class="btn btn-sm"
              [disabled]="recLoading()"
              (click)="loadRecommendation(true)"
            >
              {{ recLoading() ? 'Thinking...' : 'Refresh' }}
            </button>
          </div>

          @if (recLoading() && !recommendation()) {
            <p class="coach-muted">Analyzing your recent training...</p>
          } @else if (recError()) {
            <p class="coach-muted">{{ recError() }}</p>
          } @else {
            @if (recommendation(); as rec) {
              <p class="coach-summary">{{ rec.summary }}</p>
              @if (rec.suggestedRoutineId) {
                <div class="coach-actions">
                  <button
                    type="button"
                    class="btn btn-primary btn-sm"
                    [disabled]="starting()"
                    (click)="startSession({ routineId: rec.suggestedRoutineId! })"
                  >
                    Begin "{{ rec.suggestedRoutineName }}"
                  </button>
                </div>
              }
            }
          }
        </div>
      </section>

      @if (routines().length > 0) {
        <section class="section">
          <div class="section-head">
            <h2>Quick Start Routines</h2>
            <a routerLink="/routines" class="link">All Routines →</a>
          </div>
          <div class="routine-grid">
            @for (routine of routines().slice(0, 4); track routine.id) {
              <div class="card routine-quick-card">
                <div>
                  <div class="routine-name">{{ routine.name }}</div>
                  <div class="routine-meta">{{ routine.exercises.length }} exercises</div>
                </div>
                <button
                  type="button"
                  class="btn btn-primary btn-sm"
                  [disabled]="starting()"
                  (click)="beginRoutine(routine)"
                >
                  Begin
                </button>
              </div>
            }
          </div>
        </section>
      }

      <section class="section">
        <div class="section-head">
          <h2>Recent Workouts</h2>
        </div>

        @if (loading()) {
          <div class="card">Loading recent workouts...</div>
        } @else if (sessions().length === 0) {
          <div class="empty-state">
            <p>No completed workouts yet.</p>
            <p>Create a routine or start a quick workout to log your first session.</p>
          </div>
        } @else {
          <div class="stack">
            @for (session of sessions(); track session.id) {
              <a [routerLink]="['/history', session.id]" class="card session-card">
                <div class="row session-top">
                  <div>
                    <div class="session-title">{{ session.title }}</div>
                    <div class="session-date">{{ formatDateTime(session.startedAt) }}</div>
                  </div>
                  <div class="row">
                    <span class="badge" [class.badge-strava]="session.source === 'strava'">
                      {{ session.source }}
                    </span>
                    <span class="badge badge-muted">{{ session.activityType }}</span>
                  </div>
                </div>

                <div class="session-stats">
                  <span>⏱ {{ formatDuration(session.durationSeconds) }}</span>
                  @if (session.source === 'manual') {
                    <span>🏋️ {{ session.exerciseCount }} exercises · {{ session.completedSetCount }} sets</span>
                    <span>📦 {{ session.totalVolume }} {{ auth.preferredUnit() }}</span>
                  } @else if (session.distanceMeters) {
                    <span>📍 {{ formatDistance(session.distanceMeters, auth.preferredUnit()) }}</span>
                    @if (session.elevationGainM) {
                      <span>⛰ {{ session.elevationGainM }} m</span>
                    }
                  }
                </div>
              </a>
            }
          </div>
        }
      </section>
    </div>
  `,
  styles: [`
    .section {
      margin-bottom: 1.75rem;
    }
    .section-head {
      display: flex;
      align-items: center;
      justify-content: space-between;
      margin-bottom: 0.75rem;
      h2 {
        margin: 0;
        font-size: 1.05rem;
        color: var(--text-muted);
        font-weight: 600;
      }
    }
    .link {
      color: var(--accent);
      font-size: 0.88rem;
      font-weight: 600;
    }
    .routine-grid {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(220px, 1fr));
      gap: 0.75rem;
    }
    .routine-quick-card {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 0.75rem;
    }
    .routine-name {
      font-weight: 600;
    }
    .routine-meta {
      font-size: 0.82rem;
      color: var(--text-muted);
    }
    .session-card {
      display: block;
      transition: border-color 0.15s ease;
      &:hover {
        border-color: var(--accent);
      }
    }
    .session-top {
      justify-content: space-between;
      margin-bottom: 0.6rem;
    }
    .session-title {
      font-size: 1.05rem;
      font-weight: 600;
    }
    .session-date {
      font-size: 0.82rem;
      color: var(--text-muted);
    }
    .session-stats {
      display: flex;
      flex-wrap: wrap;
      gap: 1rem;
      font-size: 0.86rem;
      color: var(--text-muted);
    }
    .coach-card {
      border-color: rgba(34, 211, 238, 0.35);
      background: linear-gradient(180deg, rgba(34, 211, 238, 0.06), var(--bg-card));
    }
    .coach-card-head {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 0.75rem;
      margin-bottom: 0.55rem;
    }
    .coach-title {
      font-weight: 700;
      font-size: 0.98rem;
      color: var(--accent);
    }
    .coach-summary {
      margin: 0;
      font-size: 0.93rem;
      line-height: 1.5;
      white-space: pre-line;
    }
    .coach-muted {
      margin: 0;
      font-size: 0.88rem;
      color: var(--text-muted);
    }
    .coach-actions {
      margin-top: 0.8rem;
    }
  `]
})
export class HomeComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  readonly auth = inject(AuthService);

  readonly loading = signal(true);
  readonly starting = signal(false);
  readonly error = signal<string | null>(null);
  readonly sessions = signal<WorkoutSessionSummaryDto[]>([]);
  readonly routines = signal<RoutineDto[]>([]);
  readonly recommendation = signal<CoachRecommendationResponse | null>(null);
  readonly recLoading = signal(true);
  readonly recError = signal<string | null>(null);

  readonly formatDuration = formatDuration;
  readonly formatDistance = formatDistance;
  readonly formatDateTime = formatDateTime;

  ngOnInit(): void {
    forkJoin({
      sessions: this.api.listSessions('completed', 25, 0),
      routines: this.api.listRoutines()
    }).subscribe({
      next: ({ sessions, routines }) => {
        this.sessions.set(sessions);
        this.routines.set(routines);
        this.loading.set(false);
      },
      error: () => {
        this.error.set('Could not load recent workouts.');
        this.loading.set(false);
      }
    });

    this.loadRecommendation(false);
  }

  loadRecommendation(refresh: boolean): void {
    this.recLoading.set(true);
    this.recError.set(null);
    this.api.getCoachRecommendation(refresh).subscribe({
      next: (rec) => {
        this.recommendation.set(rec);
        this.recLoading.set(false);
      },
      error: (err) => {
        this.recError.set(err?.error?.error ?? 'Coach recommendation is unavailable right now.');
        this.recLoading.set(false);
      }
    });
  }

  beginRoutine(routine: RoutineDto): void {
    this.startSession({ routineId: routine.id });
  }

  startEmpty(): void {
    this.startSession({ title: 'Quick Workout' });
  }

  startSession(payload: { routineId?: string; title?: string }): void {
    this.starting.set(true);
    this.error.set(null);
    this.api.startSession(payload).subscribe({
      next: (session) => {
        this.starting.set(false);
        void this.router.navigate(['/workout', session.id]);
      },
      error: (err) => {
        this.error.set(err?.error?.error ?? 'Failed to start workout session.');
        this.starting.set(false);
      }
    });
  }
}
