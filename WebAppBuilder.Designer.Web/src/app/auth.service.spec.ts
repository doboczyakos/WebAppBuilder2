import { TestBed } from '@angular/core/testing';
import { HttpClientTestingModule, HttpTestingController } from '@angular/common/http/testing';
import { AuthService } from './auth.service';
import { Router } from '@angular/router';
import { config } from './../config';

describe('AuthService', () => {
  let service: AuthService;
  let httpMock: HttpTestingController;
  let routerSpy: jasmine.SpyObj<Router>;

  beforeEach(() => {
    routerSpy = jasmine.createSpyObj('Router', ['navigate']);

    TestBed.configureTestingModule({
      imports: [HttpClientTestingModule],
      providers: [
        AuthService,
        { provide: Router, useValue: routerSpy },
      ],
    });

    service = TestBed.inject(AuthService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should be created', () => {
    expect(service).toBeTruthy();
  });

  it('should call login API and update user', () => {
    const mockUser = { id: 1, name: 'John Doe' } as any; 

    service.login('test@example.com', 'password').subscribe((user) => {
      expect(user).toEqual(mockUser);
      expect(service.loggedInUser).toEqual(mockUser);
    });

    const req = httpMock.expectOne(`${config.apiUrl}/Authenticate`);
    expect(req.request.method).toBe('POST');
    req.flush(mockUser);
  });

  it('should call login API and clear user if username or password was wrong', () => {
    service.login('test@example.com', 'password').subscribe({
      next: () => {
        fail('The login should not succeed with invalid credentials');
      },
      error: (error) => {
        expect(error.message).toContain('400 Bad request');
        expect(service.loggedInUser).toBeNull();
      }
    });

    const req = httpMock.expectOne(`${config.apiUrl}/Authenticate`);
    expect(req.request.method).toBe('POST');
    req.flush({}, { status: 400, statusText: 'Bad request' });
  });

  it('should navigate to login page on logout', () => {
    service.logout();
    expect(routerSpy.navigate).toHaveBeenCalledWith(['/login']);
  });
});
