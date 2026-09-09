import { Component, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { finalize } from 'rxjs';
import { Router } from '@angular/router';

import { AuthService } from '../../core/auth.service';

@Component({
  standalone: true,
  selector: 'ea-login',
  imports: [CommonModule, ReactiveFormsModule],
  templateUrl: './login.component.html',
  styleUrls: ['./login.component.scss']
})
export class LoginComponent {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  isLoading = false;
  error: string | null = null;
  success: string | null = null;

  form = new FormGroup({
    email: new FormControl<string>('', { nonNullable: true, validators: [Validators.required, Validators.email] }),
    password: new FormControl<string>('', { nonNullable: true, validators: [Validators.required] })
  });

  submit(): void {
    this.error = null;
    this.success = null;

    if (this.form.invalid || this.isLoading) return;

    this.isLoading = true;
    this.auth
      .login(this.form.getRawValue())
      .pipe(finalize(() => (this.isLoading = false)))
      .subscribe({
        next: (res) => {
          if (res.ok) {
            this.success = `Logged in${res.user?.name ? ` as ${res.user.name}` : ''}.`;
            // navigate to home
            void this.router.navigateByUrl('/');
            return;
          }
          this.error = res.reason ?? 'Login failed.';
        },
        error: () => {
          this.error = 'Request failed. See Network/Console.';
        }
      });
  }
}
