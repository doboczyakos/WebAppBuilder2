import { CommonModule } from '@angular/common';
import { Component } from '@angular/core';
import { RouterModule } from '@angular/router';
import { AuthService } from './auth.service';

@Component({
  selector: 'app-root',
  templateUrl: './app.component.html',
  standalone: true,
  imports: [CommonModule, RouterModule]
})
export class AppComponent {
  get user() { return this.authService.loggedInUser; };

  constructor(private authService: AuthService) {
  }

  logout() {
    this.authService.logout();
  }
}
