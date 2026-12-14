import { Component, OnInit, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { RoutineDto } from '../../core/models/trakker.models';
import { ApiService } from '../../core/services/api.service';
import { AuthService } from '../../core/services/auth.service';

@Component({
  selector: 'app-routines-list',
  standalone: true,
  imports: [RouterLink],
  template: `
    <div class="page">
      <div class="page-header">
        <div>
          <h1 class="page-title">Routines</h1>
          <p class="page-subtitle">Reusable workout templates. Press Begin to start a live session.</p>
        </div>
        <a routerLink="/routines/new" class="btn btn-primary">+ New Routine</a>
      </div>

      @if (error()) {
        <div class="error-banner">{{ error() }}</div>
      }

      @if (loading()) {
        <div class="card">Loading routines...</div>
      } @else if (routines().length === 0) {
        <div class="empty-state">
          <p>No routines yet.</p>
          <a routerLink="/routines/new" class="btn btn-primary">Create Your First Routine</a>
        </div>
      } @else {
        <div class="stack">
          @for (routine of routines(); track routine.id) {
            <div class="card routine-card">
              <div class="row routine-top">
                <div>
                  <h3 class="routine-title">{{ routine.name }}</h3>
                  @if (routine.notes) {
                    <p class="routine-notes">{{ routine.notes }}</p>
                  }
                </div>
                <div class="row">
                  <button
                    type="button"
                    class="btn btn-primary btn-sm"
                    [disabled]="startingId() === routine.id"
                    (click)="begin(routine)"
                  >
                    {{ startingId() === routine.id ? 'Starting...' : 'Begin' }}
                  </button>
                  <a [routerLink]="['/routines', routine.id, 'edit']" class="btn btn-sm">Edit</a>
                  <button type="button" class="btn btn-danger btn-sm" (click)="archive(routine)">Archive</button>
                </div>
              </div>

              <div class="exercise-chips">
                @for (ex of routine.exercises; track ex.id) {
                  <span class="chip">
                    {{ ex.exerciseName }} · {{ ex.targetSets }}×
                    @if (ex.targetReps) {
                      {{ ex.targetReps }}
                    } @else if (ex.targetSec) {
                      {{ ex.targetSec }}s
                    } @else {
                      sets
                    }
                    @if (ex.targetWeight) {
                      &#64; {{ ex.targetWeight }} {{ auth.preferredUnit() }}
                    }
                  </span>
                }
              </div>
            </div>
          }
        </div>
      }
    </div>
  `,
  styles: [`
    .routine-top {
      justify-content: space-between;
      align-items: flex-start;
      margin-bottom: 0.75rem;
    }
    .routine-title {
      margin: 0;
      font-size: 1.12rem;
    }
    .routine-notes {
      margin: 0.25rem 0 0;
      color: var(--text-muted);
      font-size: 0.86rem;
    }
    .exercise-chips {
      display: flex;
      flex-wrap: wrap;
      gap: 0.45rem;
    }
    .chip {
      font-size: 0.8rem;
      padding: 0.25rem 0.6rem;
      border-radius: 8px;
      background: var(--bg-input);
      border: 1px solid var(--border);
      color: var(--text-muted);
    }
  `]
})
export class RoutinesListComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  readonly auth = inject(AuthService);

  readonly loading = signal(true);
  readonly startingId = signal<string | null>(null);
  readonly error = signal<string | null>(null);
  readonly routines = signal<RoutineDto[]>([]);

  ngOnInit(): void {
    this.api.listRoutines().subscribe({
      next: (list) => {
        this.routines.set(list);
        this.loading.set(false);
      },
      error: () => {
        this.error.set('Could not load routines.');
        this.loading.set(false);
      }
    });
  }

  begin(routine: RoutineDto): void {
    this.startingId.set(routine.id);
    this.error.set(null);
    this.api.startSession({ routineId: routine.id }).subscribe({
      next: (session) => {
        this.startingId.set(null);
        void this.router.navigate(['/workout', session.id]);
      },
      error: (err) => {
        this.error.set(err?.error?.error ?? 'Could not start workout.');
        this.startingId.set(null);
      }
    });
  }

  archive(routine: RoutineDto): void {
    this.api.deleteRoutine(routine.id, false).subscribe({
      next: () => {
        this.routines.update((curr) => curr.filter((r) => r.id !== routine.id));
      },
      error: () => {
        this.error.set('Could not archive routine.');
      }
    });
  }
}
