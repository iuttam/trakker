import { Injectable, computed, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Router } from '@angular/router';
import { Observable, tap } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AuthResponse, UserDto, WeightUnit } from '../models/trakker.models';

const TOKEN_KEY = 'trakker_jwt';
const USER_KEY = 'trakker_user';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly baseUrl = environment.apiUrl;

  private readonly _token = signal<string | null>(localStorage.getItem(TOKEN_KEY));
  private readonly _user = signal<UserDto | null>(this.readStoredUser());

  readonly token = this._token.asReadonly();
  readonly currentUser = this._user.asReadonly();
  readonly isAuthenticated = computed(() => !!this._token() && !!this._user());
  readonly preferredUnit = computed<WeightUnit>(() => this._user()?.preferredUnit ?? 'lbs');

  devLogin(email: string, displayName?: string): Observable<AuthResponse> {
    return this.http
      .post<AuthResponse>(`${this.baseUrl}/api/auth/dev`, { email, displayName })
      .pipe(tap((res) => this.persistAuth(res)));
  }

  socialLogin(provider: 'google' | 'apple', idToken: string, displayName?: string): Observable<AuthResponse> {
    return this.http
      .post<AuthResponse>(`${this.baseUrl}/api/auth/social`, { provider, idToken, displayName })
      .pipe(tap((res) => this.persistAuth(res)));
  }

  refreshMe(): Observable<UserDto> {
    return this.http
      .get<UserDto>(`${this.baseUrl}/api/me`)
      .pipe(tap((user) => this.updateStoredUser(user)));
  }

  updateMe(payload: { displayName?: string; preferredUnit?: WeightUnit }): Observable<UserDto> {
    return this.http
      .patch<UserDto>(`${this.baseUrl}/api/me`, payload)
      .pipe(tap((user) => this.updateStoredUser(user)));
  }

  logout(redirect = true): void {
    localStorage.removeItem(TOKEN_KEY);
    localStorage.removeItem(USER_KEY);
    this._token.set(null);
    this._user.set(null);
    if (redirect) {
      void this.router.navigateByUrl('/login');
    }
  }

  private persistAuth(res: AuthResponse): void {
    localStorage.setItem(TOKEN_KEY, res.token);
    localStorage.setItem(USER_KEY, JSON.stringify(res.user));
    this._token.set(res.token);
    this._user.set(res.user);
  }

  private updateStoredUser(user: UserDto): void {
    localStorage.setItem(USER_KEY, JSON.stringify(user));
    this._user.set(user);
  }

  private readStoredUser(): UserDto | null {
    const raw = localStorage.getItem(USER_KEY);
    if (!raw) return null;
    try {
      return JSON.parse(raw) as UserDto;
    } catch {
      return null;
    }
  }
}
