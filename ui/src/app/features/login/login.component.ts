import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { environment } from '../../../environments/environment';
import { AuthService } from '../../core/services/auth.service';

declare global {
  interface Window {
    google?: {
      accounts: {
        id: {
          initialize: (cfg: { client_id: string; callback: (resp: { credential: string }) => void }) => void;
          renderButton: (el: HTMLElement, opts: Record<string, unknown>) => void;
        };
      };
    };
    AppleID?: {
      auth: {
        init: (cfg: Record<string, unknown>) => void;
        signIn: () => Promise<{ authorization?: { id_token?: string } }>;
      };
    };
  }
}

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [FormsModule],
  template: `
    <div class="login-shell">
      <div class="login-card card">
        <div class="brand">
          <img src="icons/trakker-icon.svg" alt="Trakker" class="brand-logo" />
          <div>
            <h1>Trakker</h1>
            <p>Gym routines, live sets, and hybrid activity logs.</p>
          </div>
        </div>

        @if (error()) {
          <div class="error-banner">{{ error() }}</div>
        }

        <div class="stack">
          @if (googleClientId) {
            <div id="google-signin-btn"></div>
          } @else {
            <button type="button" class="btn social-btn" [disabled]="loading()" (click)="onMissingOAuth('Google')">
              Continue with Google
            </button>
          }

          <button type="button" class="btn social-btn" [disabled]="loading()" (click)="signInWithApple()">
            Continue with Apple
          </button>
        </div>

        @if (enableDevLogin) {
          <div class="divider"><span>Local Development</span></div>
          <form class="stack" (ngSubmit)="signInDev()">
            <label class="field">
              <span>Email</span>
              <input
                class="input"
                type="email"
                name="email"
                [(ngModel)]="devEmail"
                placeholder="athlete@local.dev"
                required
              />
            </label>
            <label class="field">
              <span>Display Name</span>
              <input
                class="input"
                type="text"
                name="displayName"
                [(ngModel)]="devName"
                placeholder="Alex"
              />
            </label>
            <button type="submit" class="btn btn-primary" [disabled]="loading()">
              {{ loading() ? 'Signing in...' : 'Dev Sign In' }}
            </button>
          </form>
        }
      </div>
    </div>
  `,
  styles: [`
    .login-shell {
      min-height: 100vh;
      display: grid;
      place-items: center;
      padding: 1.25rem;
    }
    .login-card {
      width: 100%;
      max-width: 420px;
      padding: 1.65rem;
    }
    .brand {
      display: flex;
      align-items: center;
      gap: 0.9rem;
      margin-bottom: 1.5rem;
      h1 {
        margin: 0;
        font-size: 1.55rem;
      }
      p {
        margin: 0.2rem 0 0;
        color: var(--text-muted);
        font-size: 0.88rem;
      }
    }
    .brand-logo {
      width: 48px;
      height: 48px;
      border-radius: 12px;
    }
    .social-btn {
      width: 100%;
      padding: 0.7rem 1rem;
    }
    .divider {
      display: flex;
      align-items: center;
      gap: 0.75rem;
      margin: 1.35rem 0 1rem;
      color: var(--text-dim);
      font-size: 0.78rem;
      text-transform: uppercase;
      letter-spacing: 0.06em;
      &::before,
      &::after {
        content: '';
        flex: 1;
        height: 1px;
        background: var(--border);
      }
    }
    .field {
      display: flex;
      flex-direction: column;
      gap: 0.35rem;
      font-size: 0.85rem;
      color: var(--text-muted);
    }
  `]
})
export class LoginComponent implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  readonly googleClientId = environment.googleClientId;
  readonly appleClientId = environment.appleClientId;
  readonly enableDevLogin = environment.enableDevLogin;

  readonly loading = signal(false);
  readonly error = signal<string | null>(null);

  devEmail = 'athlete@local.dev';
  devName = 'Athlete';

  ngOnInit(): void {
    if (this.googleClientId) {
      this.initGoogleSdk();
    }
  }

  onMissingOAuth(provider: string): void {
    this.error.set(`${provider} Sign-In requires a configured client ID in environment settings. Use Dev Sign In locally.`);
  }

  async signInWithApple(): Promise<void> {
    if (!this.appleClientId) {
      this.onMissingOAuth('Apple');
      return;
    }
    if (!window.AppleID) {
      this.error.set('Apple Sign-In SDK is not loaded.');
      return;
    }
    this.error.set(null);
    this.loading.set(true);
    try {
      window.AppleID.auth.init({
        clientId: this.appleClientId,
        scope: 'name email',
        redirectURI: window.location.origin,
        usePopup: true
      });
      const result = await window.AppleID.auth.signIn();
      const idToken = result.authorization?.id_token;
      if (!idToken) {
        throw new Error('Apple Sign-In did not return an ID token.');
      }
      this.auth.socialLogin('apple', idToken).subscribe({
        next: () => void this.router.navigateByUrl('/'),
        error: (err) => {
          this.error.set(err?.error?.error ?? 'Apple Sign-In failed.');
          this.loading.set(false);
        }
      });
    } catch (err) {
      this.error.set(err instanceof Error ? err.message : 'Apple Sign-In cancelled.');
      this.loading.set(false);
    }
  }

  signInDev(): void {
    if (!this.devEmail.trim()) return;
    this.error.set(null);
    this.loading.set(true);
    this.auth.devLogin(this.devEmail.trim(), this.devName.trim() || undefined).subscribe({
      next: () => void this.router.navigateByUrl('/'),
      error: (err) => {
        this.error.set(err?.error?.error ?? 'Unable to sign in. Check that the API is running.');
        this.loading.set(false);
      }
    });
  }

  private initGoogleSdk(): void {
    const script = document.createElement('script');
    script.src = 'https://accounts.google.com/gsi/client';
    script.async = true;
    script.defer = true;
    script.onload = () => {
      const container = document.getElementById('google-signin-btn');
      if (!window.google || !container) return;
      window.google.accounts.id.initialize({
        client_id: this.googleClientId,
        callback: ({ credential }) => {
          this.loading.set(true);
          this.auth.socialLogin('google', credential).subscribe({
            next: () => void this.router.navigateByUrl('/'),
            error: (err) => {
              this.error.set(err?.error?.error ?? 'Google Sign-In failed.');
              this.loading.set(false);
            }
          });
        }
      });
      window.google.accounts.id.renderButton(container, {
        theme: 'filled_black',
        size: 'large',
        width: 360
      });
    };
    document.head.appendChild(script);
  }
}
