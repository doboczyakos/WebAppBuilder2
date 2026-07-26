import { TestBed } from '@angular/core/testing';
import { Router, RouterStateSnapshot } from '@angular/router';
import { authGuard } from './auth.guard';
import { AuthService } from './auth.service';

describe('authGuard', () => {
  let mockAuthService: jasmine.SpyObj<AuthService>;
  let mockRouter: jasmine.SpyObj<Router>;

  beforeEach(() => {
    mockAuthService = jasmine.createSpyObj('AuthService', ['']);
    mockRouter = jasmine.createSpyObj('Router', ['navigate']);

    TestBed.configureTestingModule({
      providers: [
        { provide: AuthService, useValue: mockAuthService },
        { provide: Router, useValue: mockRouter },
      ],
    });
  });

  it('should allow access if user is logged in', () => {
    (mockAuthService as any).loggedInUser = { username: 'testUser' };

    TestBed.runInInjectionContext(() => {
      const result = authGuard(null as any, { url: '/protected' } as RouterStateSnapshot);

      expect(result).toBeTrue();
      expect(mockRouter.navigate).not.toHaveBeenCalled();
    });
  });

  it('should redirect to login if user is not logged in', () => {
    (mockAuthService as any).loggedInUser = null;

    TestBed.runInInjectionContext(() => {
      const result = authGuard(null as any, { url: '/protected' } as RouterStateSnapshot);

      expect(result).toBeFalse();
      expect(mockRouter.navigate).toHaveBeenCalledWith(['/login'], {
        queryParams: { returnUrl: '/protected' },
      });
    });
  });
});
