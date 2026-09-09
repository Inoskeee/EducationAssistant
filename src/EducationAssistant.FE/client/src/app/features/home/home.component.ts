import { Component, computed, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '../../core/auth.service';

@Component({
  standalone: true,
  selector: 'ea-home',
  imports: [CommonModule, RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './home.component.html',
  styleUrls: ['./home.component.scss']
})
export class HomeComponent {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  user = computed(() => this.auth.user);
  isStudent = computed(() => this.auth.isStudent());
  isTeacher = computed(() => this.auth.isTeacher());

  logout(): void {
    this.auth.logout();
    void this.router.navigateByUrl('/login');
  }
}
