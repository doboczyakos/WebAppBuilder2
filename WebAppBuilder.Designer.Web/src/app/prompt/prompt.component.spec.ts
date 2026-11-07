import { ComponentFixture, TestBed } from '@angular/core/testing';
import { PromptComponent } from './prompt.component';
import { DIALOG_DATA, DialogRef } from '@angular/cdk/dialog';
import { FormsModule } from '@angular/forms';
import { By } from '@angular/platform-browser';

describe('PromptComponent', () => {
  let component: PromptComponent;
  let fixture: ComponentFixture<PromptComponent>;
  let dialogRefSpy: jasmine.SpyObj<DialogRef<String | true | null>>;

  beforeEach(async () => {
    dialogRefSpy = jasmine.createSpyObj('DialogRef', ['close']);

    await TestBed.configureTestingModule({
      imports: [FormsModule, PromptComponent],
      declarations: [],
      providers: [
        { provide: DIALOG_DATA, useValue: { validate: (value: string) => (value.length < 5 ? 'Too short' : null) } },
        { provide: DialogRef, useValue: dialogRefSpy },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(PromptComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should return null for validation error if no validate function or value', () => {
    component.data = {};
    component.value = undefined;
    expect(component.getValidationError()).toBeNull();

    component.data = { validate: () => null };
    expect(component.getValidationError()).toBeNull();
  });

  it('should return validation error if validate function returns an error', () => {
    component.value = '123';
    expect(component.getValidationError()).toBe('Too short');
  });

  it('should close dialog with value when okClicked and valid input', () => {
    component.value = 'Valid Input';
    component.data = { validate: () => null };
    component.okClicked();

    expect(dialogRefSpy.close).toHaveBeenCalledWith('Valid Input');
  });

  it('should not close dialog when okClicked with invalid input', () => {
    component.value = '123';
    component.okClicked();

    expect(dialogRefSpy.close).not.toHaveBeenCalled();
  });

  it('should close dialog with null when cancelClicked is called', () => {
    component.cancelClicked();

    expect(dialogRefSpy.close).toHaveBeenCalledWith(null);
  });

  it('should bind value to input field and update component', () => {
    const inputElement = fixture.debugElement.query(By.css('input'));
    inputElement.nativeElement.value = 'Test Value';
    inputElement.nativeElement.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    expect(component.value).toBe('Test Value');
  });

  it('should close dialog with true when okClicked in confirmation mode', () => {
    component.data = { message: 'Discard the changes?' };
    component.okClicked();

    expect(dialogRefSpy.close).toHaveBeenCalledWith(true);
  });

  it('should show the message instead of the input in confirmation mode', () => {
    component.data = { header: 'Discard changes', message: 'Discard the changes?' };
    fixture.detectChanges();

    expect(fixture.debugElement.query(By.css('input'))).toBeNull();
    expect(fixture.nativeElement.textContent).toContain('Discard the changes?');
  });
});
