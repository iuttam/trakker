import { Component, OnInit, effect, inject, signal } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { ApiService } from './core/services/api.service';
import { AuthService } from './core/services/auth.service';
import { CoachDrawerComponent } from './features/coach/coach-drawer.component';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive, CoachDrawerComponent],
  template: `
    @if (auth.isAuthenticated()) {
      <header class="topbar">
        <div class="topbar-inner">
          <a routerLink="/" class="brand-link">
            <img src="icons/trakker-icon.svg" alt="Trakker" class="brand-icon" />
            <span>Trakker</span>
          </a>

          <nav class="desktop-nav">
            <a routerLink="/" routerLinkActive="active" [routerLinkActiveOptions]="{ exact: true }">Home</a>
            <a routerLink="/routines" routerLinkActive="active">Routines</a>
            <a routerLink="/exercises" routerLinkActive="active">Catalog</a>
            <a routerLink="/profile" routerLinkActive="active">Profile</a>
          </nav>

          <button type="button" class="btn btn-sm coach-trigger" (click)="coachOpen.set(true)">
            ✨ Ask Coach
          </button>
        </div>
      </header>

      @if (api.activeSession(); as live) {
        <a [routerLink]="['/workout', live.id]" class="active-banner">
          <span>🔥 Live Workout in Progress: <strong>{{ live.title }}</strong></span>
          <span class="resume-pill">Resume →</span>
        </a>
      }
    }

    <main>
      <router-outlet />
    </main>

    @if (auth.isAuthenticated()) {
      <app-coach-drawer [open]="coachOpen()" (close)="coachOpen.set(false)" />

      <nav class="mobile-nav">
        <a routerLink="/" routerLinkActive="active" [routerLinkActiveOptions]="{ exact: true }">Home</a>
        <a routerLink="/routines" routerLinkActive="active">Routines</a>
        <a routerLink="/exercises" routerLinkActive="active">Catalog</a>
        <a routerLink="/profile" routerLinkActive="active">Profile</a>
      </nav>
    }
  `,
  styles: [`
    .topbar {
      position: sticky;
      top: 0;
      z-index: 30;
      background: rgba(11, 15, 23, 0.9);
      backdrop-filter: blur(10px);
      border-bottom: 1px solid var(--border);
    }
    .topbar-inner {
      max-width: 920px;
      margin: 0 auto;
      padding: 0.7rem 1rem;
      display: flex;
      align-items: center;
      justify-content: space-between;
    }
    .brand-link {
      display: flex;
      align-items: center;
      gap: 0.55rem;
      font-weight: 700;
      font-size: 1.08rem;
    }
    .brand-icon {
      width: 28px;
      height: 28px;
      border-radius: 7px;
    }
    .coach-trigger {
      border-color: rgba(34, 211, 238, 0.45);
      color: var(--accent);
    }
    .desktop-nav {
      display: flex;
      gap: 1rem;
      a {
        padding: 0.35rem 0.65rem;
        border-radius: 8px;
        color: var(--text-muted);
        font-weight: 600;
        font-size: 0.9rem;
        &.active {
          color: var(--accent);
          background: rgba(34, 211, 238, 0.1);
        }
      }
      @media (max-width: 640px) {
        display: none;
      }
    }
    .active-banner {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 0.75rem;
      max-width: 920px;
      margin: 0.75rem auto 0;
      padding: 0.65rem 1rem;
      border-radius: 12px;
      background: rgba(52, 211, 153, 0.14);
      border: 1px solid rgba(52, 211, 153, 0.35);
      color: var(--text);
      font-size: 0.9rem;
    }
    .resume-pill {
      color: var(--success);
      font-weight: 700;
    }
    .mobile-nav {
      display: none;
      position: fixed;
      bottom: 0;
      left: 0;
      right: 0;
      z-index: 30;
      background: rgba(18, 24, 38, 0.96);
      backdrop-filter: blur(10px);
      border-top: 1px solid var(--border);
      padding: 0.55rem 0.75rem calc(0.55rem + env(safe-area-inset-bottom));
      @media (max-width: 640px) {
        display: grid;
        grid-template-columns: repeat(4, 1fr);
        gap: 0.25rem;
      }
      a {
        text-align: center;
        padding: 0.4rem 0.25rem;
        border-radius: 8px;
        font-size: 0.82rem;
        font-weight: 600;
        color: var(--text-muted);
        &.active {
          color: var(--accent);
          background: rgba(34, 211, 238, 0.1);
        }
      }
    }
  `]
})
export class AppComponent implements OnInit {
  readonly auth = inject(AuthService);
  readonly api = inject(ApiService);
  readonly coachOpen = signal(false);

  constructor() {
    effect(() => {
      if (this.auth.isAuthenticated()) {
        this.api.refreshActiveSession().subscribe();
      } else {
        this.api.activeSession.set(null);
      }
    });
  }

  ngOnInit(): void {
    if (this.auth.isAuthenticated()) {
      this.auth.refreshMe().subscribe({
        error: () => {
          // 401 is handled by authInterceptor; transient offline errors are ignored.
        }
      });
    }
  }
}
