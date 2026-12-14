import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { WeightUnit } from '../../core/models/trakker.models';
import { AuthService } from '../../core/services/auth.service';

@Component({
  selector: 'app-profile',
  standalone: true,
  imports: [FormsModule],
  template: `
    <div class="page">
      <div class="page-header">
        <div>
          <h1 class="page-title">Profile & Preferences</h1>
          <p class="page-subtitle">Manage your display name, units, and account.</p>
        </div>
      </div>

      @if (error()) {
        <div class="error-banner">{{ error() }}</div>
      }
      @if (saved()) {
        <div class="success-banner">Preferences saved.</div>
      }

      <div class="card stack form-card">
        <div class="field">
          <span>Email</span>
          <input class="input" [value]="auth.currentUser()?.email ?? ''" disabled />
        </div>

        <label class="field">
          <span>Display Name</span>
          <input class="input" [(ngModel)]="displayName" maxlength="120" />
        </label>

        <div class="field">
          <span>Preferred Weight Unit</span>
          <div class="row">
            <button
              type="button"
              class="btn"
              [class.btn-primary]="preferredUnit === 'lbs'"
              (click)="preferredUnit = 'lbs'"
            >
              lbs
            </button>
            <button
              type="button"
              class="btn"
              [class.btn-primary]="preferredUnit === 'kg'"
              (click)="preferredUnit = 'kg'"
            >
              kg
            </button>
          </div>
        </div>

        <div class="row actions">
          <button type="button" class="btn btn-primary" [disabled]="saving()" (click)="save()">
            {{ saving() ? 'Saving...' : 'Save Preferences' }}
          </button>
          <button type="button" class="btn btn-danger" (click)="auth.logout()">
            Sign Out
          </button>
        </div>
      </div>
    </div>
  `,
  styles: [`
    .form-card {
      max-width: 520px;
    }
    .field {
      display: flex;
      flex-direction: column;
      gap: 0.35rem;
      font-size: 0.86rem;
      color: var(--text-muted);
    }
    .actions {
      justify-content: space-between;
      margin-top: 0.5rem;
    }
    .success-banner {
      background: var(--success-bg);
      border: 1px solid rgba(52, 211, 153, 0.35);
      color: var(--success);
      border-radius: var(--radius-sm);
      padding: 0.7rem 0.9rem;
      margin-bottom: 1rem;
      font-size: 0.9rem;
    }
  `]
})
export class ProfileComponent implements OnInit {
  readonly auth = inject(AuthService);

  displayName = '';
  preferredUnit: WeightUnit = 'lbs';

  readonly saving = signal(false);
  readonly saved = signal(false);
  readonly error = signal<string | null>(null);

  ngOnInit(): void {
    const user = this.auth.currentUser();
    if (user) {
      this.displayName = user.displayName;
      this.preferredUnit = user.preferredUnit;
    }
  }

  save(): void {
    if (!this.displayName.trim()) {
      this.error.set('Display name cannot be empty.');
      return;
    }
    this.saving.set(true);
    this.saved.set(false);
    this.error.set(null);

    this.auth.updateMe({
      displayName: this.displayName.trim(),
      preferredUnit: this.preferredUnit
    }).subscribe({
      next: () => {
        this.saving.set(false);
        this.saved.set(true);
      },
      error: (err) => {
        this.error.set(err?.error?.error ?? 'Failed to save preferences.');
        this.saving.set(false);
      }
    });
  }
}
