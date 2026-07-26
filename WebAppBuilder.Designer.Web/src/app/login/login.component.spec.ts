import { ComponentFixture, TestBed } from '@angular/core/testing';
import { LoginComponent } from './login.component';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, ActivatedRoute } from '@angular/router';
import { AuthService } from './../auth.service';
import { of, throwError } from 'rxjs';
import { DialogRef } from '@angular/cdk/dialog';

describe('LoginComponent', () => {
  let component: LoginComponent;
  let fixture: ComponentFixture<LoginComponent>;
  let authServiceSpy: jasmine.SpyObj<AuthService>;
  let routerSpy: jasmine.SpyObj<Router>;
  let dialogRefSpy: jasmine.SpyObj<DialogRef>;
  let activatedRouteSpy: jasmine.SpyObj<ActivatedRoute>;

  beforeEach(async () => {
    authServiceSpy = jasmine.createSpyObj('AuthService', ['login']);
    routerSpy = jasmine.createSpyObj('Router', ['navigateByUrl']);
    dialogRefSpy = jasmine.createSpyObj('DialogRef', ['close']);
    activatedRouteSpy = {
      snapshot: { queryParams: { returnUrl: '/' } },
    } as any;

    await TestBed.configureTestingModule({
      imports: [LoginComponent, ReactiveFormsModule],
      providers: [
        { provide: AuthService, useValue: authServiceSpy },
        { provide: Router, useValue: routerSpy },
        { provide: DialogRef, useValue: dialogRefSpy },
        { provide: ActivatedRoute, useValue: activatedRouteSpy },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(LoginComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should initialize the form on init', () => {
    expect(component.form).toBeTruthy();
    expect(component.form.controls['username']).toBeTruthy();
    expect(component.form.controls['password']).toBeTruthy();
  });

  it('should not submit if form is invalid', () => {
    component.onSubmit();
    expect(component.submitted).toBeTrue();
    expect(authServiceSpy.login).not.toHaveBeenCalled();
  });

  it('should call AuthService login on valid form submission', () => {
    component.form.setValue({ username: 'testuser', password: 'password' });
    authServiceSpy.login.and.returnValue(of({}));
    component.onSubmit();
    expect(authServiceSpy.login).toHaveBeenCalledWith('testuser', 'password');
    expect(component.loading).toBeTrue();
  });

  it('should handle successful login and close dialog', () => {
    component.form.setValue({ username: 'testuser', password: 'password' });
    authServiceSpy.login.and.returnValue(of({}));
    component.dialogRef = dialogRefSpy;

    component.onSubmit();
    expect(dialogRefSpy.close).toHaveBeenCalled();
  });

  it('should handle successful login and navigate', () => {
    component.form.setValue({ username: 'testuser', password: 'password' });
    authServiceSpy.login.and.returnValue(of({}));
    component.dialogRef = undefined;

    component.onSubmit();
    expect(routerSpy.navigateByUrl).toHaveBeenCalled();
  });

  it('should handle login error', () => {
    component.form.setValue({ username: 'testuser', password: 'password' });
    authServiceSpy.login.and.returnValue(throwError(() => new Error('Login failed')));

    component.onSubmit();
    expect(component.loginError).toBe('Login failed');
    expect(component.loading).toBeFalse();
  });
});
