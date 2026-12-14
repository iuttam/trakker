import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { forkJoin, of } from 'rxjs';
import { ExerciseDto, TrackingType, UpsertRoutineExerciseRequest } from '../../core/models/trakker.models';
import { ApiService } from '../../core/services/api.service';
import { AuthService } from '../../core/services/auth.service';

interface DraftRoutineExercise {
  exercise: ExerciseDto;
  targetSets: number;
  targetReps: number | null;
  targetWeight: number | null;
  targetSec: number | null;
  notes: string;
}

@Component({
  selector: 'app-routine-editor',
  standalone: true,
  imports: [FormsModule, RouterLink],
  template: `
    <div class="page">
      <div class="page-header">
        <div>
          <h1 class="page-title">{{ isEdit() ? 'Edit Routine' : 'New Routine' }}</h1>
          <p class="page-subtitle">Build your exercise sequence and target sets.</p>
        </div>
        <a routerLink="/routines" class="btn">Back</a>
      </div>

      @if (error()) {
        <div class="error-banner">{{ error() }}</div>
      }

      @if (loading()) {
        <div class="card">Loading routine builder...</div>
      } @else {
        <div class="builder-layout">
          <div class="stack">
            <div class="card stack">
              <label class="field">
                <span>Routine Name</span>
                <input class="input" [(ngModel)]="name" placeholder="e.g. Push Day, Upper & Core" maxlength="120" />
              </label>
              <label class="field">
                <span>Notes (optional)</span>
                <textarea class="textarea" rows="2" [(ngModel)]="notes" placeholder="Warmup cues, tempo, focus..."></textarea>
              </label>
            </div>

            @if (selectedExercises().length === 0) {
              <div class="empty-state">Select exercises from the catalog panel to add them to this routine.</div>
            } @else {
              @for (item of selectedExercises(); track item.exercise.id + '-' + $index; let idx = $index) {
                <div class="card stack">
                  <div class="row item-head">
                    <div>
                      <strong>{{ idx + 1 }}. {{ item.exercise.name }}</strong>
                      <div class="item-sub">{{ item.exercise.category }} · {{ item.exercise.trackingType }}</div>
                    </div>
                    <div class="row">
                      <button type="button" class="btn btn-sm" [disabled]="idx === 0" (click)="move(idx, -1)">↑</button>
                      <button type="button" class="btn btn-sm" [disabled]="idx === selectedExercises().length - 1" (click)="move(idx, 1)">↓</button>
                      <button type="button" class="btn btn-danger btn-sm" (click)="remove(idx)">Remove</button>
                    </div>
                  </div>

                  <div class="targets-grid">
                    <label class="field">
                      <span>Target Sets</span>
                      <input class="input" type="number" min="1" max="30" [(ngModel)]="item.targetSets" />
                    </label>
                    @if (showsReps(item.exercise.trackingType)) {
                      <label class="field">
                        <span>Target Reps</span>
                        <input class="input" type="number" min="0" [(ngModel)]="item.targetReps" />
                      </label>
                    }
                    @if (showsWeight(item.exercise.trackingType)) {
                      <label class="field">
                        <span>Target Weight ({{ auth.preferredUnit() }})</span>
                        <input class="input" type="number" min="0" step="0.5" [(ngModel)]="item.targetWeight" />
                      </label>
                    }
                    @if (showsDuration(item.exercise.trackingType)) {
                      <label class="field">
                        <span>Target Sec</span>
                        <input class="input" type="number" min="0" [(ngModel)]="item.targetSec" />
                      </label>
                    }
                  </div>
                </div>
              }
            }

            <div class="row">
              <button type="button" class="btn btn-primary" [disabled]="saving()" (click)="save()">
                {{ saving() ? 'Saving...' : 'Save Routine' }}
              </button>
            </div>
          </div>

          <aside class="card catalog-picker stack">
            <h3>Add Exercises</h3>
            <input
              class="input"
              type="search"
              placeholder="Search catalog..."
              [ngModel]="catalogSearch()"
              (ngModelChange)="catalogSearch.set($event)"
            />
            <div class="picker-list">
              @for (ex of filteredCatalog(); track ex.id) {
                <button type="button" class="picker-item" (click)="addExercise(ex)">
                  <span>
                    <strong>{{ ex.name }}</strong>
                    <small>{{ ex.category }}{{ ex.muscleGroup ? ' · ' + ex.muscleGroup : '' }}</small>
                  </span>
                  <span class="add-plus">+</span>
                </button>
              }
            </div>
          </aside>
        </div>
      }
    </div>
  `,
  styles: [`
    .builder-layout {
      display: grid;
      grid-template-columns: 1.5fr 1fr;
      gap: 1rem;
      align-items: start;
      @media (max-width: 820px) {
        grid-template-columns: 1fr;
      }
    }
    .field {
      display: flex;
      flex-direction: column;
      gap: 0.3rem;
      font-size: 0.84rem;
      color: var(--text-muted);
    }
    .item-head {
      justify-content: space-between;
    }
    .item-sub {
      font-size: 0.8rem;
      color: var(--text-muted);
    }
    .targets-grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(110px, 1fr));
      gap: 0.65rem;
    }
    .catalog-picker {
      position: sticky;
      top: 4.5rem;
      h3 {
        margin: 0;
        font-size: 1rem;
      }
    }
    .picker-list {
      max-height: 440px;
      overflow-y: auto;
      display: flex;
      flex-direction: column;
      gap: 0.4rem;
    }
    .picker-item {
      display: flex;
      align-items: center;
      justify-content: space-between;
      text-align: left;
      width: 100%;
      padding: 0.55rem 0.7rem;
      background: var(--bg-input);
      border: 1px solid var(--border);
      border-radius: var(--radius-sm);
      cursor: pointer;
      strong {
        display: block;
        font-size: 0.9rem;
      }
      small {
        color: var(--text-muted);
        font-size: 0.76rem;
      }
      &:hover {
        border-color: var(--accent);
      }
    }
    .add-plus {
      font-size: 1.15rem;
      color: var(--accent);
      font-weight: 700;
    }
  `]
})
export class RoutineEditorComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  readonly auth = inject(AuthService);

  readonly routineId = signal<string | null>(null);
  readonly isEdit = computed(() => !!this.routineId());
  readonly loading = signal(true);
  readonly saving = signal(false);
  readonly error = signal<string | null>(null);

  readonly catalog = signal<ExerciseDto[]>([]);
  readonly catalogSearch = signal('');
  readonly selectedExercises = signal<DraftRoutineExercise[]>([]);

  name = '';
  notes = '';

  readonly filteredCatalog = computed(() => {
    const q = this.catalogSearch().trim().toLowerCase();
    return this.catalog().filter((ex) => {
      if (!q) return true;
      return ex.name.toLowerCase().includes(q) || (ex.muscleGroup?.toLowerCase().includes(q) ?? false);
    });
  });

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get('id');
    this.routineId.set(id);

    forkJoin({
      exercises: this.api.listExercises(),
      routine: id ? this.api.getRoutine(id) : of(null)
    }).subscribe({
      next: ({ exercises, routine }) => {
        this.catalog.set(exercises);
        if (routine) {
          this.name = routine.name;
          this.notes = routine.notes ?? '';
          const byId = new Map(exercises.map((e) => [e.id, e]));
          this.selectedExercises.set(
            routine.exercises
              .map((re) => {
                const ex = byId.get(re.exerciseId);
                if (!ex) return null;
                return {
                  exercise: ex,
                  targetSets: re.targetSets,
                  targetReps: re.targetReps,
                  targetWeight: re.targetWeight,
                  targetSec: re.targetSec,
                  notes: re.notes ?? ''
                };
              })
              .filter((x): x is DraftRoutineExercise => x !== null)
          );
        }
        this.loading.set(false);
      },
      error: () => {
        this.error.set('Could not load routine builder.');
        this.loading.set(false);
      }
    });
  }

  addExercise(ex: ExerciseDto): void {
    const draft: DraftRoutineExercise = {
      exercise: ex,
      targetSets: 3,
      targetReps: this.showsReps(ex.trackingType) ? 10 : null,
      targetWeight: this.showsWeight(ex.trackingType) ? 45 : null,
      targetSec: this.showsDuration(ex.trackingType) ? 60 : null,
      notes: ''
    };
    this.selectedExercises.update((curr) => [...curr, draft]);
  }

  move(index: number, delta: number): void {
    this.selectedExercises.update((curr) => {
      const next = [...curr];
      const target = index + delta;
      if (target < 0 || target >= next.length) return curr;
      [next[index], next[target]] = [next[target], next[index]];
      return next;
    });
  }

  remove(index: number): void {
    this.selectedExercises.update((curr) => curr.filter((_, idx) => idx !== index));
  }

  save(): void {
    if (!this.name.trim()) {
      this.error.set('Routine name is required.');
      return;
    }
    if (this.selectedExercises().length === 0) {
      this.error.set('Add at least one exercise to the routine.');
      return;
    }

    const exercises: UpsertRoutineExerciseRequest[] = this.selectedExercises().map((item) => ({
      exerciseId: item.exercise.id,
      targetSets: item.targetSets,
      targetReps: item.targetReps,
      targetWeight: item.targetWeight,
      targetSec: item.targetSec,
      notes: item.notes.trim() || null
    }));

    const payload = {
      name: this.name.trim(),
      notes: this.notes.trim() || null,
      exercises
    };

    this.saving.set(true);
    this.error.set(null);

    const request$ = this.routineId()
      ? this.api.updateRoutine(this.routineId()!, payload)
      : this.api.createRoutine(payload);

    request$.subscribe({
      next: () => {
        this.saving.set(false);
        void this.router.navigateByUrl('/routines');
      },
      error: (err) => {
        this.error.set(err?.error?.error ?? 'Failed to save routine.');
        this.saving.set(false);
      }
    });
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
}
