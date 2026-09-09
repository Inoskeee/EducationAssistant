import { inject, Injectable } from '@angular/core';
import { BehaviorSubject, map, Observable, tap } from 'rxjs';
import { InternalApiService } from './internal-api.service';
import { LoginRequest, LoginResponse, UserDto, UserRole } from './api.types';

const TOKEN_KEY = 'ea.auth.token';
const USER_KEY = 'ea.auth.user';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly api = inject(InternalApiService);
  private readonly _token$ = new BehaviorSubject<string | null>(localStorage.getItem(TOKEN_KEY));
  private readonly _user$ = new BehaviorSubject<UserDto | null>(this.readStoredUser());

  readonly token$: Observable<string | null> = this._token$.asObservable();
  readonly user$: Observable<UserDto | null> = this._user$.asObservable();
  get token(): string | null {
    return this._token$.value;
  }

  get user(): UserDto | null {
    return this._user$.value;
  }

  get role(): UserRole | null {
    return this._user$.value?.role ?? null;
  }

  login(dto: LoginRequest): Observable<LoginResponse> {
    return this.api.login(dto).pipe(
      tap((res) => {
        if (res.ok && res.token) {
          localStorage.setItem(TOKEN_KEY, res.token);
          this._token$.next(res.token);

          if (res.user) {
            localStorage.setItem(USER_KEY, JSON.stringify(res.user));
            this._user$.next(res.user);
          }
        }
      })
    );
  }

  logout(): void {
    localStorage.removeItem(TOKEN_KEY);
    localStorage.removeItem(USER_KEY);
    this._token$.next(null);
    this._user$.next(null);
  }

  isAuthenticated$(): Observable<boolean> {
    return this.token$.pipe(map((t) => !!t));
  }

  isTeacher(): boolean {
    return roleIsTeacher(this.role);
  }

  isStudent(): boolean {
    return roleIsStudent(this.role);
  }

  private readStoredUser(): UserDto | null {
    try {
      const raw = localStorage.getItem(USER_KEY);
      if (!raw) return null;
      return JSON.parse(raw) as UserDto;
    } catch {
      return null;
    }
  }
}

// Helpers for enum-as-number scenarios
export function roleIsTeacher(role: UserRole | null): boolean {
  if (role == null) return false;
  if (typeof role === 'string') return role.toLowerCase() === 'teacher';
  // Numeric fallback: matches backend UserRole enum (None=0, Student=1, Teacher=2, Administrator=3)
  return role === 2;
}

export function roleIsStudent(role: UserRole | null): boolean {
  if (role == null) return false;
  if (typeof role === 'string') return role.toLowerCase() === 'student';
  return role === 1;
}
