import { DIALOG_DATA, DialogRef } from '@angular/cdk/dialog';
import { CommonModule } from '@angular/common';
import { Component, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';

@Component({
  templateUrl: './prompt.component.html',
  styleUrl: './prompt.component.css',
  standalone: true,
  imports: [CommonModule, FormsModule]
})
export class PromptComponent {
  data = inject(DIALOG_DATA);
  value?: String;

  constructor(public dialogRef: DialogRef<String | true | null>) {
  }

  getValidationError() {
    if (typeof (this.data.validate) != "function" || !this.value)
      return null;
    return this.data.validate(this.value);
  }

  okClicked() {
    if (this.data.message)
      this.dialogRef.close(true);
    else if (this.value && !this.getValidationError())
      this.dialogRef.close(this.value);
    return false;
  }

  cancelClicked() {
    this.dialogRef.close(null);
    return false;
  }
}
