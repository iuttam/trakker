import { Component, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { WorkoutSessionDetailDto } from '../../core/models/trakker.models';
import { ApiService } from '../../core/services/api.service';
import { AuthService } from '../../core/services/auth.service';
import { formatDateTime, formatDistance, formatDuration } from '../../core/utils/format';

@Component({
  selector: 'app-session-detail',
  standalone: true,
  imports: [RouterLink],
  template: `
    <div class="page">
      <div class="page-header">
        <div>
          <a routerLink="/" class="back-link">← Back to Feed</a>
          @if (session(); as s) {
            <h1 class="page-title">{{ s.title }}</h1>
            <p class="page-subtitle">
              {{ formatDateTime(s.startedAt) }} · ⏱ {{ formatDuration(s.durationSeconds) }}
            </p>
          }
        </div>
      </div>

      @if (error()) {
        <div class="error-banner">{{ error() }}</div>
      }

      @if (loading()) {
        <div class="card">Loading workout summary...</div>
      } @else {
        @if (session(); as s) {
        @if (s.notes) {
          <div class="card notes-card">{{ s.notes }}</div>
        }

        @if (s.distanceMeters) {
          <div class="card row cardio-card">
            <span>📍 Distance: <strong>{{ formatDistance(s.distanceMeters, auth.preferredUnit()) }}</strong></span>
            @if (s.elevationGainM) {
              <span>⛰ Elevation: <strong>{{ s.elevationGainM }} m</strong></span>
            }
          </div>
        }

        <div class="stack">
          @for (ex of s.exercises; track ex.id) {
            <div class="card">
              <div class="row ex-head">
                <strong>{{ ex.exerciseName }}</strong>
                @if (ex.addedOnTheFly) {
                  <span class="badge">Added on the fly</span>
                }
              </div>
              <div class="set-list">
                @for (st of ex.sets; track st.id) {
                  <div class="set-item" [class.incomplete]="!st.isCompleted">
                    <span class="set-label">Set {{ st.isWarmup ? 'W' : st.setNumber }}</span>
                    <span>
                      @if (st.weight !== null) {
                        {{ st.weight }} {{ auth.preferredUnit() }}
                      }
                      @if (st.reps !== null) {
                        × {{ st.reps }} reps
                      }
                      @if (st.durationSeconds !== null) {
                        {{ st.durationSeconds }}s
                      }
                      @if (st.rpe !== null) {
                        · RPE {{ st.rpe }}
                      }
                    </span>
                    <span class="status-dot">{{ st.isCompleted ? '✓' : '—' }}</span>
                  </div>
                }
              </div>
            </div>
          }
        </div>
        }
      }
    </div>
  `,
  styles: [`
    .back-link {
      display: inline-block;
      margin-bottom: 0.45rem;
      color: var(--accent);
      font-size: 0.88rem;
      font-weight: 600;
    }
    .notes-card,
    .cardio-card {
      margin-bottom: 1rem;
    }
    .ex-head {
      justify-content: space-between;
      margin-bottom: 0.65rem;
    }
    .set-list {
      display: flex;
      flex-direction: column;
      gap: 0.35rem;
    }
    .set-item {
      display: flex;
      justify-content: space-between;
      padding: 0.35rem 0.5rem;
      border-radius: 8px;
      background: var(--bg-input);
      font-size: 0.9rem;
      &.incomplete {
        opacity: 0.5;
      }
    }
    .set-label {
      color: var(--text-muted);
      font-weight: 600;
    }
    .status-dot {
      color: var(--success);
      font-weight: 700;
    }
  `]
})
export class SessionDetailComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly route = inject(ActivatedRoute);
  readonly auth = inject(AuthService);

  readonly loading = signal(true);
  readonly error = signal<string | null>(null);
  readonly session = signal<WorkoutSessionDetailDto | null>(null);

  readonly formatDateTime = formatDateTime;
  readonly formatDuration = formatDuration;
  readonly formatDistance = formatDistance;

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get('id');
    if (!id) {
      this.loading.set(false);
      return;
    }

    this.api.getSession(id).subscribe({
      next: (detail) => {
        this.session.set(detail);
        this.loading.set(false);
      },
      error: () => {
        this.error.set('Could not load workout detail.');
        this.loading.set(false);
      }
    });
  }
}
