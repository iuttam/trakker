import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ExerciseCategory, ExerciseDto, TrackingType } from '../../core/models/trakker.models';
import { ApiService } from '../../core/services/api.service';

@Component({
  selector: 'app-exercise-catalog',
  standalone: true,
  imports: [FormsModule],
  template: `
    <div class="page">
      <div class="page-header">
        <div>
          <h1 class="page-title">Exercise Catalog</h1>
          <p class="page-subtitle">30 built-in exercises plus your custom movements.</p>
        </div>
        <button type="button" class="btn btn-primary" (click)="showForm.set(!showForm())">
          {{ showForm() ? 'Cancel' : '+ Custom Exercise' }}
        </button>
      </div>

      @if (error()) {
        <div class="error-banner">{{ error() }}</div>
      }

      @if (showForm()) {
        <form class="card stack create-card" (ngSubmit)="createExercise()">
          <h3>New Custom Exercise</h3>
          <div class="grid-2">
            <label class="field">
              <span>Name</span>
              <input class="input" name="name" [(ngModel)]="newName" placeholder="e.g. Bulgarian Split Squat" required />
            </label>
            <label class="field">
              <span>Category</span>
              <select class="select" name="category" [(ngModel)]="newCategory">
                <option value="strength">Strength</option>
                <option value="core">Core</option>
                <option value="cardio">Cardio</option>
                <option value="mobility">Mobility</option>
              </select>
            </label>
            <label class="field">
              <span>Tracking Type</span>
              <select class="select" name="trackingType" [(ngModel)]="newTrackingType">
                <option value="weight_reps">Weight &amp; Reps</option>
                <option value="bodyweight_reps">Bodyweight Reps</option>
                <option value="duration">Duration (sec)</option>
                <option value="distance_duration">Distance / Duration</option>
              </select>
            </label>
            <label class="field">
              <span>Muscle Group</span>
              <input class="input" name="muscleGroup" [(ngModel)]="newMuscleGroup" placeholder="e.g. legs, chest, core" />
            </label>
            <label class="field">
              <span>Default Rest (sec)</span>
              <input class="input" type="number" min="0" max="3600" name="restSec" [(ngModel)]="newRestSec" />
            </label>
          </div>
          <div class="row">
            <button type="submit" class="btn btn-primary" [disabled]="saving()">
              {{ saving() ? 'Creating...' : 'Create Exercise' }}
            </button>
          </div>
        </form>
      }

      <div class="filters row">
        <input
          class="input search-input"
          type="search"
          placeholder="Search exercises or muscle group..."
          [ngModel]="search()"
          (ngModelChange)="search.set($event)"
        />
        <div class="row">
          @for (cat of categories; track cat) {
            <button
              type="button"
              class="btn btn-sm"
              [class.btn-primary]="selectedCategory() === cat"
              (click)="selectedCategory.set(cat)"
            >
              {{ cat }}
            </button>
          }
        </div>
      </div>

      @if (loading()) {
        <div class="card">Loading catalog...</div>
      } @else if (filteredExercises().length === 0) {
        <div class="empty-state">No exercises match your filters.</div>
      } @else {
        <div class="stack">
          @for (ex of filteredExercises(); track ex.id) {
            <div class="card ex-row">
              <div>
                <div class="row">
                  <span class="ex-name">{{ ex.name }}</span>
                  @if (ex.isCustom) {
                    <span class="badge">Custom</span>
                  }
                </div>
                <div class="ex-meta">
                  <span>{{ ex.category }}</span>
                  @if (ex.muscleGroup) {
                    <span>· {{ ex.muscleGroup }}</span>
                  }
                  <span>· {{ formatTracking(ex.trackingType) }}</span>
                  @if (ex.defaultRestSec) {
                    <span>· {{ ex.defaultRestSec }}s rest</span>
                  }
                </div>
              </div>
              @if (ex.isCustom) {
                <button type="button" class="btn btn-danger btn-sm" (click)="deleteExercise(ex)">
                  Delete
                </button>
              }
            </div>
          }
        </div>
      }
    </div>
  `,
  styles: [`
    .create-card {
      margin-bottom: 1.25rem;
      h3 {
        margin: 0;
        font-size: 1.05rem;
      }
    }
    .grid-2 {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(210px, 1fr));
      gap: 0.75rem;
    }
    .field {
      display: flex;
      flex-direction: column;
      gap: 0.3rem;
      font-size: 0.84rem;
      color: var(--text-muted);
    }
    .filters {
      justify-content: space-between;
      margin-bottom: 1rem;
    }
    .search-input {
      max-width: 340px;
    }
    .ex-row {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 1rem;
    }
    .ex-name {
      font-weight: 600;
    }
    .ex-meta {
      margin-top: 0.2rem;
      display: flex;
      gap: 0.45rem;
      flex-wrap: wrap;
      font-size: 0.82rem;
      color: var(--text-muted);
    }
  `]
})
export class ExerciseCatalogComponent implements OnInit {
  private readonly api = inject(ApiService);

  readonly categories = ['all', 'strength', 'core', 'cardio', 'mobility'] as const;
  readonly selectedCategory = signal<string>('all');
  readonly search = signal('');
  readonly loading = signal(true);
  readonly saving = signal(false);
  readonly showForm = signal(false);
  readonly error = signal<string | null>(null);
  readonly exercises = signal<ExerciseDto[]>([]);

  newName = '';
  newCategory: ExerciseCategory = 'strength';
  newTrackingType: TrackingType = 'weight_reps';
  newMuscleGroup = '';
  newRestSec = 90;

  readonly filteredExercises = computed(() => {
    const term = this.search().trim().toLowerCase();
    const cat = this.selectedCategory();
    return this.exercises().filter((ex) => {
      if (cat !== 'all' && ex.category !== cat) return false;
      if (!term) return true;
      return (
        ex.name.toLowerCase().includes(term) ||
        (ex.muscleGroup?.toLowerCase().includes(term) ?? false)
      );
    });
  });

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.api.listExercises().subscribe({
      next: (list) => {
        this.exercises.set(list);
        this.loading.set(false);
      },
      error: () => {
        this.error.set('Could not load exercises.');
        this.loading.set(false);
      }
    });
  }

  createExercise(): void {
    if (!this.newName.trim()) return;
    this.saving.set(true);
    this.error.set(null);

    this.api.createExercise({
      name: this.newName.trim(),
      category: this.newCategory,
      muscleGroup: this.newMuscleGroup.trim() || null,
      trackingType: this.newTrackingType,
      defaultRestSec: this.newRestSec
    }).subscribe({
      next: (created) => {
        this.exercises.update((curr) => [...curr, created].sort((a, b) => a.name.localeCompare(b.name)));
        this.newName = '';
        this.newMuscleGroup = '';
        this.showForm.set(false);
        this.saving.set(false);
      },
      error: (err) => {
        this.error.set(err?.error?.error ?? 'Failed to create exercise.');
        this.saving.set(false);
      }
    });
  }

  deleteExercise(ex: ExerciseDto): void {
    this.error.set(null);
    this.api.deleteExercise(ex.id).subscribe({
      next: () => {
        this.exercises.update((curr) => curr.filter((e) => e.id !== ex.id));
      },
      error: (err) => {
        this.error.set(err?.error?.error ?? 'Could not delete exercise.');
      }
    });
  }

  formatTracking(type: TrackingType): string {
    switch (type) {
      case 'weight_reps':
        return 'Weight × Reps';
      case 'bodyweight_reps':
        return 'Bodyweight Reps';
      case 'duration':
        return 'Duration';
      case 'distance_duration':
        return 'Distance / Duration';
    }
  }
}
