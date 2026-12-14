import { Component, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import {
  ExerciseDto,
  ExerciseSetDto,
  SessionExerciseDto,
  TrackingType,
  WorkoutSessionDetailDto
} from '../../core/models/trakker.models';
import { ApiService } from '../../core/services/api.service';
import { AuthService } from '../../core/services/auth.service';
import { formatDuration } from '../../core/utils/format';

@Component({
  selector: 'app-live-workout',
  standalone: true,
  imports: [FormsModule],
  template: `
    <div class="page">
      @if (loading()) {
        <div class="card">Loading workout session...</div>
      } @else {
        @if (session(); as current) {
        <div class="live-header card">
          <div>
            <div class="row">
              <h1 class="page-title">{{ current.title }}</h1>
              <span class="badge badge-success">{{ current.status === 'in_progress' ? 'Live' : current.status }}</span>
            </div>
            <div class="live-meta">
              <span>⏱ {{ formatDuration(elapsedSec()) }}</span>
              <span>✅ {{ completedSetCount() }} / {{ totalSetCount() }} sets</span>
            </div>
          </div>
          <div class="row">
            <button type="button" class="btn btn-danger btn-sm" [disabled]="busy()" (click)="discard()">
              Discard
            </button>
            <button type="button" class="btn btn-success" [disabled]="busy()" (click)="openFinishModal.set(true)">
              Finish
            </button>
          </div>
        </div>

        @if (restRemainingSec() > 0) {
          <div class="rest-bar card row">
            <span>Rest Timer: <strong>{{ formatDuration(restRemainingSec()) }}</strong></span>
            <div class="row">
              <button type="button" class="btn btn-sm" (click)="adjustRest(15)">+15s</button>
              <button type="button" class="btn btn-sm" (click)="skipRest()">Skip</button>
            </div>
          </div>
        }

        @if (error()) {
          <div class="error-banner">{{ error() }}</div>
        }

        <div class="stack">
          @for (ex of current.exercises; track ex.id) {
            <div class="card exercise-card">
              <div class="row ex-header">
                <div>
                  <div class="row">
                    <h3>{{ ex.exerciseName }}</h3>
                    @if (ex.addedOnTheFly) {
                      <span class="badge">Added</span>
                    }
                  </div>
                  <div class="ex-sub">{{ ex.category }}{{ ex.muscleGroup ? ' · ' + ex.muscleGroup : '' }}</div>
                </div>
                <button
                  type="button"
                  class="btn btn-danger btn-sm"
                  (click)="removeExercise(ex)"
                  title="Remove exercise"
                >
                  Remove
                </button>
              </div>

              <div class="sets-table">
                <div class="set-row set-head">
                  <span>Set</span>
                  @if (showsWeight(ex.trackingType)) {
                    <span>{{ auth.preferredUnit() }}</span>
                  }
                  @if (showsReps(ex.trackingType)) {
                    <span>Reps</span>
                  }
                  @if (showsDuration(ex.trackingType)) {
                    <span>Sec</span>
                  }
                  <span>RPE</span>
                  <span>Done</span>
                  <span></span>
                </div>

                @for (st of ex.sets; track st.id) {
                  <div class="set-row" [class.set-completed]="st.isCompleted">
                    <span class="set-num">{{ st.isWarmup ? 'W' : st.setNumber }}</span>

                    @if (showsWeight(ex.trackingType)) {
                      <input
                        class="input set-input"
                        type="number"
                        step="0.5"
                        min="0"
                        [(ngModel)]="st.weight"
                        (change)="saveSet(ex, st)"
                        aria-label="Weight"
                      />
                    }

                    @if (showsReps(ex.trackingType)) {
                      <input
                        class="input set-input"
                        type="number"
                        min="0"
                        [(ngModel)]="st.reps"
                        (change)="saveSet(ex, st)"
                        aria-label="Reps"
                      />
                    }

                    @if (showsDuration(ex.trackingType)) {
                      <input
                        class="input set-input"
                        type="number"
                        min="0"
                        [(ngModel)]="st.durationSeconds"
                        (change)="saveSet(ex, st)"
                        aria-label="Seconds"
                      />
                    }

                    <input
                      class="input set-input"
                      type="number"
                      min="1"
                      max="10"
                      step="0.5"
                      [(ngModel)]="st.rpe"
                      (change)="saveSet(ex, st)"
                      placeholder="-"
                      aria-label="RPE"
                    />

                    <button
                      type="button"
                      class="check-btn"
                      [class.checked]="st.isCompleted"
                      (click)="toggleSetComplete(ex, st)"
                      aria-label="Toggle set completion"
                    >
                      {{ st.isCompleted ? '✓' : '' }}
                    </button>

                    <button
                      type="button"
                      class="icon-del"
                      (click)="deleteSet(ex, st)"
                      aria-label="Delete set"
                    >
                      ×
                    </button>
                  </div>
                }
              </div>

              <div class="row ex-footer">
                <button type="button" class="btn btn-sm" (click)="addSet(ex)">+ Add Set</button>
              </div>
            </div>
          }

          <button type="button" class="btn btn-primary add-ex-btn" (click)="openAddExercise()">
            + Add Exercise on the Fly
          </button>
        </div>

        @if (showExercisePicker()) {
          <div class="modal-backdrop" (click)="showExercisePicker.set(false)">
            <div class="modal card stack" (click)="$event.stopPropagation()">
              <div class="row modal-head">
                <h3>Add Exercise</h3>
                <button type="button" class="btn btn-sm" (click)="showExercisePicker.set(false)">Close</button>
              </div>
              <input
                class="input"
                type="search"
                placeholder="Search exercises..."
                [ngModel]="catalogQuery()"
                (ngModelChange)="catalogQuery.set($event)"
              />
              <div class="picker-scroll">
                @for (ex of filteredCatalog(); track ex.id) {
                  <button type="button" class="picker-row" (click)="addExerciseToSession(ex)">
                    <span>
                      <strong>{{ ex.name }}</strong>
                      <small>{{ ex.category }}{{ ex.muscleGroup ? ' · ' + ex.muscleGroup : '' }}</small>
                    </span>
                    <span>+ Add</span>
                  </button>
                }
              </div>
            </div>
          </div>
        }

        @if (openFinishModal()) {
          <div class="modal-backdrop" (click)="openFinishModal.set(false)">
            <div class="modal card stack" (click)="$event.stopPropagation()">
              <h3>Finish Workout</h3>
              <p class="modal-sub">
                Duration: {{ formatDuration(elapsedSec()) }} · {{ completedSetCount() }} sets completed
              </p>
              <label class="field">
                <span>Session Title</span>
                <input class="input" [(ngModel)]="finishTitle" maxlength="150" />
              </label>
              <label class="field">
                <span>Workout Notes (optional)</span>
                <textarea class="textarea" rows="3" [(ngModel)]="finishNotes" placeholder="How did it feel?"></textarea>
              </label>
              <div class="row modal-actions">
                <button type="button" class="btn" (click)="openFinishModal.set(false)">Keep Lifting</button>
                <button type="button" class="btn btn-success" [disabled]="busy()" (click)="confirmFinish()">
                  {{ busy() ? 'Saving...' : 'Complete Workout' }}
                </button>
              </div>
            </div>
          </div>
        }
      } @else {
        <div class="empty-state">Workout session not found.</div>
      }
      }
    </div>
  `,
  styles: [`
    .live-header {
      display: flex;
      justify-content: space-between;
      align-items: center;
      gap: 1rem;
      flex-wrap: wrap;
      margin-bottom: 1rem;
    }
    .live-meta {
      display: flex;
      gap: 1rem;
      margin-top: 0.35rem;
      color: var(--text-muted);
      font-size: 0.9rem;
    }
    .rest-bar {
      justify-content: space-between;
      margin-bottom: 1rem;
      border-color: rgba(34, 211, 238, 0.45);
      background: rgba(34, 211, 238, 0.08);
    }
    .exercise-card {
      padding: 1rem;
    }
    .ex-header {
      justify-content: space-between;
      align-items: flex-start;
      margin-bottom: 0.85rem;
      h3 {
        margin: 0;
        font-size: 1.08rem;
      }
    }
    .ex-sub {
      font-size: 0.8rem;
      color: var(--text-muted);
      margin-top: 0.15rem;
    }
    .sets-table {
      display: flex;
      flex-direction: column;
      gap: 0.45rem;
    }
    .set-row {
      display: grid;
      grid-template-columns: 38px repeat(auto-fit, minmax(56px, 1fr)) 40px 28px;
      align-items: center;
      gap: 0.45rem;
      padding: 0.3rem 0.4rem;
      border-radius: 8px;
      transition: background 0.15s ease;
    }
    .set-head {
      font-size: 0.74rem;
      color: var(--text-dim);
      text-transform: uppercase;
      letter-spacing: 0.04em;
      padding-bottom: 0.1rem;
    }
    .set-completed {
      background: rgba(52, 211, 153, 0.1);
    }
    .set-num {
      font-weight: 700;
      color: var(--text-muted);
      text-align: center;
    }
    .set-input {
      padding: 0.4rem 0.5rem;
      text-align: center;
      font-size: 0.9rem;
    }
    .check-btn {
      width: 34px;
      height: 34px;
      border-radius: 8px;
      border: 1px solid var(--border-strong);
      background: var(--bg-input);
      color: var(--text);
      font-weight: 700;
      cursor: pointer;
      &.checked {
        background: var(--success);
        color: #052e1e;
        border-color: transparent;
      }
    }
    .icon-del {
      background: transparent;
      border: none;
      color: var(--text-dim);
      font-size: 1.2rem;
      cursor: pointer;
      &:hover {
        color: var(--danger);
      }
    }
    .ex-footer {
      margin-top: 0.75rem;
    }
    .add-ex-btn {
      width: 100%;
      padding: 0.8rem;
    }
    .modal-backdrop {
      position: fixed;
      inset: 0;
      background: rgba(5, 8, 15, 0.75);
      display: grid;
      place-items: center;
      padding: 1rem;
      z-index: 50;
    }
    .modal {
      width: 100%;
      max-width: 480px;
      max-height: 85vh;
      h3 {
        margin: 0;
      }
    }
    .modal-head,
    .modal-actions {
      justify-content: space-between;
    }
    .modal-sub {
      margin: 0;
      color: var(--text-muted);
      font-size: 0.9rem;
    }
    .picker-scroll {
      overflow-y: auto;
      max-height: 380px;
      display: flex;
      flex-direction: column;
      gap: 0.45rem;
    }
    .picker-row {
      display: flex;
      justify-content: space-between;
      align-items: center;
      text-align: left;
      width: 100%;
      padding: 0.6rem 0.75rem;
      background: var(--bg-input);
      border: 1px solid var(--border);
      border-radius: var(--radius-sm);
      cursor: pointer;
      strong {
        display: block;
      }
      small {
        color: var(--text-muted);
        font-size: 0.78rem;
      }
      &:hover {
        border-color: var(--accent);
      }
    }
    .field {
      display: flex;
      flex-direction: column;
      gap: 0.3rem;
      font-size: 0.85rem;
      color: var(--text-muted);
    }
  `]
})
export class LiveWorkoutComponent implements OnInit, OnDestroy {
  private readonly api = inject(ApiService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  readonly auth = inject(AuthService);

  readonly loading = signal(true);
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  readonly session = signal<WorkoutSessionDetailDto | null>(null);

  readonly elapsedSec = signal(0);
  readonly restRemainingSec = signal(0);

  readonly showExercisePicker = signal(false);
  readonly openFinishModal = signal(false);
  readonly catalog = signal<ExerciseDto[]>([]);
  readonly catalogQuery = signal('');

  finishTitle = '';
  finishNotes = '';

  readonly formatDuration = formatDuration;

  readonly totalSetCount = computed(() =>
    this.session()?.exercises.reduce((acc, ex) => acc + ex.sets.length, 0) ?? 0
  );

  readonly completedSetCount = computed(() =>
    this.session()?.exercises.reduce(
      (acc, ex) => acc + ex.sets.filter((st) => st.isCompleted).length,
      0
    ) ?? 0
  );

  readonly filteredCatalog = computed(() => {
    const q = this.catalogQuery().trim().toLowerCase();
    return this.catalog().filter((ex) => {
      if (!q) return true;
      return ex.name.toLowerCase().includes(q) || (ex.muscleGroup?.toLowerCase().includes(q) ?? false);
    });
  });

  private timerId: ReturnType<typeof setInterval> | null = null;

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get('id');
    if (!id) {
      this.loading.set(false);
      return;
    }

    this.api.getSession(id).subscribe({
      next: (detail) => {
        if (detail.status === 'completed') {
          void this.router.navigate(['/history', detail.id]);
          return;
        }
        this.session.set(detail);
        this.api.activeSession.set(detail);
        this.finishTitle = detail.title;
        this.finishNotes = detail.notes ?? '';
        this.loading.set(false);
        this.startTimers(detail.startedAt);
      },
      error: () => {
        this.error.set('Could not load workout session.');
        this.loading.set(false);
      }
    });
  }

  ngOnDestroy(): void {
    if (this.timerId) {
      clearInterval(this.timerId);
    }
  }

  saveSet(ex: SessionExerciseDto, st: ExerciseSetDto): void {
    const current = this.session();
    if (!current) return;

    this.api.updateSet(current.id, st.id, {
      reps: st.reps,
      weight: st.weight,
      durationSeconds: st.durationSeconds,
      rpe: st.rpe,
      isWarmup: st.isWarmup,
      isCompleted: st.isCompleted
    }).subscribe({
      next: (updated) => {
        Object.assign(st, updated);
      },
      error: () => {
        this.error.set(`Failed to update ${ex.exerciseName} set ${st.setNumber}.`);
      }
    });
  }

  toggleSetComplete(ex: SessionExerciseDto, st: ExerciseSetDto): void {
    const current = this.session();
    if (!current) return;

    const nextCompleted = !st.isCompleted;
    st.isCompleted = nextCompleted;

    this.api.updateSet(current.id, st.id, {
      reps: st.reps,
      weight: st.weight,
      durationSeconds: st.durationSeconds,
      rpe: st.rpe,
      isWarmup: st.isWarmup,
      isCompleted: nextCompleted
    }).subscribe({
      next: (updated) => {
        Object.assign(st, updated);
        if (nextCompleted && ex.defaultRestSec && ex.defaultRestSec > 0) {
          this.restRemainingSec.set(ex.defaultRestSec);
        }
      },
      error: () => {
        st.isCompleted = !nextCompleted;
        this.error.set('Could not update set completion.');
      }
    });
  }

  addSet(ex: SessionExerciseDto): void {
    const current = this.session();
    if (!current) return;

    this.api.addSet(current.id, ex.id).subscribe({
      next: (newSet) => {
        ex.sets = [...ex.sets, newSet];
        this.session.set({ ...current });
      },
      error: () => this.error.set('Could not add set.')
    });
  }

  deleteSet(ex: SessionExerciseDto, st: ExerciseSetDto): void {
    const current = this.session();
    if (!current) return;

    this.api.deleteSet(current.id, st.id).subscribe({
      next: () => {
        ex.sets = ex.sets
          .filter((item) => item.id !== st.id)
          .map((item, idx) => ({ ...item, setNumber: idx + 1 }));
        this.session.set({ ...current });
      },
      error: () => this.error.set('Could not delete set.')
    });
  }

  openAddExercise(): void {
    this.showExercisePicker.set(true);
    if (this.catalog().length === 0) {
      this.api.listExercises().subscribe({
        next: (list) => this.catalog.set(list),
        error: () => this.error.set('Could not load exercise catalog.')
      });
    }
  }

  addExerciseToSession(exercise: ExerciseDto): void {
    const current = this.session();
    if (!current) return;

    this.api.addSessionExercise(current.id, { exerciseId: exercise.id, initialSets: 3 }).subscribe({
      next: (added) => {
        current.exercises = [...current.exercises, added];
        this.session.set({ ...current });
        this.showExercisePicker.set(false);
      },
      error: () => this.error.set('Could not add exercise to workout.')
    });
  }

  removeExercise(ex: SessionExerciseDto): void {
    const current = this.session();
    if (!current) return;

    this.api.removeSessionExercise(current.id, ex.id).subscribe({
      next: () => {
        current.exercises = current.exercises.filter((item) => item.id !== ex.id);
        this.session.set({ ...current });
      },
      error: () => this.error.set('Could not remove exercise.')
    });
  }

  confirmFinish(): void {
    const current = this.session();
    if (!current) return;

    this.busy.set(true);
    this.api.finishSession(current.id, {
      title: this.finishTitle.trim() || current.title,
      notes: this.finishNotes.trim() || undefined
    }).subscribe({
      next: () => {
        this.busy.set(false);
        this.openFinishModal.set(false);
        void this.router.navigateByUrl('/');
      },
      error: (err) => {
        this.error.set(err?.error?.error ?? 'Failed to finish workout.');
        this.busy.set(false);
      }
    });
  }

  discard(): void {
    const current = this.session();
    if (!current) return;
    if (!confirm('Discard this live workout? Logged sets will not appear in your history.')) {
      return;
    }

    this.busy.set(true);
    this.api.discardSession(current.id).subscribe({
      next: () => {
        this.busy.set(false);
        void this.router.navigateByUrl('/');
      },
      error: () => {
        this.error.set('Could not discard session.');
        this.busy.set(false);
      }
    });
  }

  adjustRest(delta: number): void {
    this.restRemainingSec.update((v) => Math.max(0, v + delta));
  }

  skipRest(): void {
    this.restRemainingSec.set(0);
  }

  showsWeight(type: TrackingType): boolean {
    return type === 'weight_reps';
  }

  showsReps(type: TrackingType): boolean {
    return type === 'weight_reps' || type === 'bodyweight_reps';
  }

  showsDuration(type: TrackingType): boolean {
    return type === 'duration' || type === 'distance_duration';
  }

  private startTimers(startedAtIso: string): void {
    const startedMs = new Date(startedAtIso).getTime();
    const tick = () => {
      this.elapsedSec.set(Math.max(0, Math.floor((Date.now() - startedMs) / 1000)));
      if (this.restRemainingSec() > 0) {
        this.restRemainingSec.update((v) => Math.max(0, v - 1));
      }
    };
    tick();
    this.timerId = setInterval(tick, 1000);
  }
}
