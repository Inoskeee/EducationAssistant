import { Component, inject } from '@angular/core';
import { Router } from '@angular/router';
import { AuthService } from '../../core/auth.service';

@Component({
  standalone: true,
  selector: 'ea-home-index',
  template: ''
})
export class HomeIndexComponent {
  private readonly router = inject(Router);
  private readonly auth = inject(AuthService);

  constructor() {
    // Default landing based on role
    const target = this.auth.isTeacher() ? '/analytics' : '/labs';
    void this.router.navigateByUrl(target);
  }
}
