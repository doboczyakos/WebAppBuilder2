import { CommonModule } from '@angular/common';
import { Component, ElementRef, ViewChild } from '@angular/core';
import { DesignerService, Project } from '../designer.service';
import { Dialog } from '@angular/cdk/dialog';
import { CdkDrag, CdkDragDrop, CdkDragPlaceholder, CdkDropList, CdkDropListGroup, moveItemInArray } from '@angular/cdk/drag-drop'
import { ViewModelDescriptor, ControlType, FieldDescriptor, ComplexModelDescriptor, FormOperationDescriptor, DateTimeType, NumberType, FieldType, FieldProperties, Operation } from '../viewModelDescriptor';
import { FontAwesomeModule } from '@fortawesome/angular-fontawesome';
import { faAlignJustify, faCalendar, faCalendarDays, faChevronDown, faCircleDot, faClock, faHashtag, faLock, faSquareCheck, faStopwatch, faT, faX, faPlus, faTachographDigital } from '@fortawesome/free-solid-svg-icons';
import { FormsModule, NgForm } from '@angular/forms';
import { PromptComponent } from '../prompt/prompt.component';

@Component({
  templateUrl: './form-designer.component.html',
  styleUrl: './form-designer.component.css',
  standalone: true,
  imports: [CdkDropList, CdkDropListGroup, CdkDrag, CdkDragPlaceholder, CommonModule, FontAwesomeModule, FormsModule]
})
export class FormDesignerComponent {
  public projects?: Project[];
  public selectedProject?: Project;
  public viewModels?: String[];
  public selectedViewModel?: ViewModelDescriptor;
  public selectedField?: FieldDescriptor;
  public selectedComplexType?: ComplexModelDescriptor;
  public selectedFormOperation?: FormOperationDescriptor;
  private savedViewModelSnapshot?: String;

  public isInErrorState = false;

  @ViewChild("selectedFieldForm") selectedFieldForm!: NgForm;
  @ViewChild("selectedFormOperationForm") selectedFormOperationForm!: NgForm;
  @ViewChild("propertiesOptionsTextarea") propertiesOptionsTextarea: ElementRef<HTMLTextAreaElement> | undefined;

  faX = faX;
  faPlus = faPlus;
  public get ControlType() {
    return ControlType;
  }
  public get ControlTypes() {
    return Object.values(ControlType).filter(value => typeof value === "string");
  }

  public get DateTimeTypes() {
    return Object.values(DateTimeType).filter(value => typeof value === "string");
  }

  public get NumberTypes() {
    return Object.values(NumberType).filter(value => typeof value === "string");
  }

  public get Operations() {
    return Object.values(Operation).filter(value => typeof value === "string");
  }

  constructor(private designerService: DesignerService, private dialog: Dialog) {
  }

  ngOnInit() {
    this.designerService.getProjects().subscribe({
      next: (data) => { this.isInErrorState = false; this.projects = data; },
      error: (error) => { console.error(error); this.isInErrorState = true; this.clearSelected(); delete this.selectedViewModel; delete this.selectedProject; }
    });
  }

  projectSelected(id: number) {
    const filteredProjects = this.projects?.filter(p => p.id == id);
    if (filteredProjects && filteredProjects.length > 0) {
      this.selectedProject = filteredProjects[0];
      this.designerService.getViewModels(this.selectedProject.id).subscribe({
        next: (data) => { this.isInErrorState = false; this.clearSelected(); delete this.selectedViewModel; this.viewModels = data; },
        error: (error) => { console.error(error); this.isInErrorState = true; this.clearSelected(); delete this.selectedViewModel; this.viewModels = undefined; }
      });
    }
  }

  addNewViewModel() {
    if (this.viewModels) {
      const dialogRef = this.dialog.open(PromptComponent, {
        data: {
          header: "New ViewModel",
          label: "Name",
          validate: (value: String) => { return !this.viewModels || this.viewModels.filter(vm => vm.toLowerCase() == value.toLowerCase()).length == 0 ? null : "ViewModel's name must be unique"; }
        }
      });
      dialogRef.closed.subscribe(result => {
        if (this.selectedProject && this.viewModels && result) {
          const viewModelName = result as String;
          this.viewModels.push(viewModelName);
          this.clearSelected();
          this.selectedViewModel = { projectId: this.selectedProject.id, name: viewModelName, fields: [] as FieldDescriptor[], operations: [] as FormOperationDescriptor[] } as ViewModelDescriptor;
          this.savedViewModelSnapshot = "";
        }
      });
      return dialogRef;
    }
    return null;
  }

  viewModelSelected(name: String) {
    if (this.selectedProject) {
      if (this.selectedViewModel && this.viewModels && !this.savedViewModelSnapshot) {
        const selectedViewModelIndex = this.viewModels.indexOf(this.selectedViewModel.name);
        if (selectedViewModelIndex >= 0)
          this.viewModels.splice(selectedViewModelIndex, 1);
      }
      this.designerService.getViewModel(this.selectedProject.id, name).subscribe({
        next: (data) => {
          this.isInErrorState = false;
          this.clearSelected();
          this.selectedViewModel = data;
          this.savedViewModelSnapshot = JSON.stringify(this.selectedViewModel);
        },
        error: (error) => { console.error(error); this.isInErrorState = true; this.clearSelected(); delete this.selectedViewModel; delete this.savedViewModelSnapshot; }
      });
    }
  }

  saveViewModel() {
    if (this.isSelectedFieldFormValid() && this.isSelectedFormOperationFormValid() && this.selectedViewModel) {
      this.designerService.saveViewModel(this.selectedViewModel).subscribe({
        next: () => this.savedViewModelSnapshot = JSON.stringify(this.selectedViewModel),
        error: (error) => console.error(error)
      });
    }
  }

  hasViewModelChanges(viewModel?: String | undefined) {
    return (!viewModel || this.selectedViewModel?.name == viewModel) && this.savedViewModelSnapshot != JSON.stringify(this.selectedViewModel);
  }

  isFormControl(controlType: ControlType) {
    if (controlType.toString() != ControlType[ControlType.CheckBox]
      && controlType.toString() != ControlType[ControlType.DropDownList]
      && controlType.toString() != ControlType[ControlType.RadioButtons])
      return true;
    return false;
  }

  controlTypeEquals(controlType1: ControlType, controlType2: number) {
    return controlType1.toString() === ControlType[controlType2];
  }

  getToolboxIcon(controlType: ControlType | String) {
    switch (controlType.toString()) {
      case ControlType[ControlType.CheckBox]:
        return faSquareCheck;
      case ControlType[ControlType.TextArea]:
        return faAlignJustify;
      case ControlType[ControlType.TextBox]:
        return faT;
      case ControlType[ControlType.DropDownList]:
        return faChevronDown;
      case ControlType[ControlType.RadioButtons]:
        return faCircleDot;
      case "ComplexType":
        return faTachographDigital;
    }
    return this.getIcon(controlType);
  }

  getIcon(controlType: ControlType | String) {
    switch (controlType.toString()) {
      case ControlType[ControlType.Password]:
        return faLock;
      case ControlType[ControlType.Date]:
        return faCalendar;
      case ControlType[ControlType.DateTime]:
        return faCalendarDays;
      case ControlType[ControlType.Time]:
        return faClock;
      case ControlType[ControlType.Duration]:
        return faStopwatch;
      case ControlType[ControlType.NumericTextBox]:
        return faHashtag;
    }
    return null;
  }

  isSelectedFieldFormValid() {
    return !this.selectedField || (this.selectedFieldForm?.valid ?? true);
  }

  isSelectedFormOperationFormValid() {
    return !this.selectedFormOperation || (this.selectedFormOperationForm?.valid ?? true);
  }

  dropField(event: CdkDragDrop<FieldDescriptor[]>) {
    if (this.selectedViewModel) {
      if (event.container == event.previousContainer) {
        moveItemInArray(this.selectedViewModel.fields, event.previousIndex, event.currentIndex);
      } else if (this.isSelectedFieldFormValid() && this.isSelectedFormOperationFormValid() && event.item.data) {
        let newField: FieldDescriptor;
        if (event.item.data == "ComplexType") {
          newField = { type: { complexType: { fields: [] as FieldDescriptor[] } as ComplexModelDescriptor } as FieldType, properties: {} as FieldProperties } as FieldDescriptor;
        } else {
          const controlType = event.item.data as ControlType;
          newField = { type: { controlType: controlType } as FieldType, properties: {} as FieldProperties } as FieldDescriptor;
          if (newField.type.controlType && newField.type.controlType.toString() == ControlType[ControlType.DateTime])
            newField.properties.dateTimeType = DateTimeType[DateTimeType.TimeZoneDependent] as any;
        }

        this.selectedViewModel.fields.splice(event.currentIndex, 0, newField);

        this.selectedField = newField;
        delete this.selectedComplexType;        
        delete this.selectedFormOperation;
      }
    }
  }

  noDropPredicate() {
    return false;
  }

  addFieldTo(complexType: ComplexModelDescriptor) {
    if (this.isSelectedFieldFormValid() && this.isSelectedFormOperationFormValid()) {
      const newField = { type: { controlType: ControlType[ControlType.TextBox] as any } as FieldType, properties: {} as FieldProperties } as FieldDescriptor;
      if (newField.type.controlType && newField.type.controlType.toString() == ControlType[ControlType.DateTime])
        newField.properties.dateTimeType = DateTimeType[DateTimeType.TimeZoneDependent] as any;
      complexType.fields.push(newField);

      this.selectedField = newField;
      this.selectedComplexType = complexType;
      delete this.selectedFormOperation;
    }
  }

  removeField(field: FieldDescriptor, containingComplexType?: ComplexModelDescriptor) {
    if (this.selectedViewModel) {
      if (field == this.selectedField || field.type.complexType == this.selectedComplexType)
        this.clearSelected();
      const fieldIndex = (containingComplexType ?? this.selectedViewModel).fields.indexOf(field);
      if (fieldIndex >= 0)
        (containingComplexType ?? this.selectedViewModel).fields.splice(fieldIndex, 1);
    }
  }

  fieldSelected(field: FieldDescriptor, containingComplexType?: ComplexModelDescriptor) {
    if (this.isSelectedFieldFormValid() && this.isSelectedFormOperationFormValid()) {
      this.selectedField = field;
      this.selectedComplexType = containingComplexType;
      setTimeout(() => { if (this.propertiesOptionsTextarea) this.resizeTextAreaToContent(this.propertiesOptionsTextarea.nativeElement); });
      delete this.selectedFormOperation;
    }
  }

  getButtonClass(formOperation: FormOperationDescriptor) {
    switch (formOperation.operation.toString()) {
      case Operation[Operation.Save]:
        return "btn-primary";
      case Operation[Operation.Cancel]:
        return "btn-secondary";
    }

    return "btn-dark";
  }

  addFormOperation() {
    if (this.selectedViewModel && this.isSelectedFieldFormValid() && this.isSelectedFormOperationFormValid()) {
      const newFormOperation = { operation: Operation[Operation.Custom] as any } as FormOperationDescriptor;
      this.selectedViewModel.operations.push(newFormOperation);
      this.formOperationSelected(newFormOperation);
    }
  }

  removeFormOperation(formOperation: FormOperationDescriptor) {
    if (this.selectedViewModel) {
      if (formOperation == this.selectedFormOperation)
        this.clearSelected();
      const operationIndex = this.selectedViewModel.operations.indexOf(formOperation);
      if (operationIndex >= 0)
        this.selectedViewModel.operations.splice(operationIndex, 1);
    }
  }

  formOperationSelected(formOperation: FormOperationDescriptor) {
    if (this.isSelectedFieldFormValid() && this.isSelectedFormOperationFormValid()) {
      delete this.selectedField;
      delete this.selectedComplexType;
      this.selectedFormOperation = formOperation;
    }
  }

  isFormOperationNameEditable(formOperation: FormOperationDescriptor) {
    switch (formOperation.operation.toString()) {
      case Operation[Operation.Save]:
      case Operation[Operation.Cancel]:
        formOperation.name = formOperation.operation.toString();
        return false;
    }

    return true;
  }

  elementfocused(element: HTMLElement | any) {
    if (this.isSelectedFieldFormValid() && this.isSelectedFormOperationFormValid()) {
      this.clearSelected();
    } else {
      element.blur();
    }
  }

  clearSelected() {
    delete this.selectedField;
    delete this.selectedComplexType;
    delete this.selectedFormOperation;
  }

  tryExpandTextarea(textarea: HTMLTextAreaElement | any, keyCode: number) {
    if (keyCode == 13) {
      const linesCount = textarea.value?.split('\n').length ?? 1;
      textarea.style.height = (((linesCount + 1) * textarea.scrollHeight) / linesCount) + "px";
    }
  }

  resizeTextAreaToContent(textarea: HTMLTextAreaElement | any) {
    textarea.style.height = "0";
    textarea.style.height = textarea.scrollHeight + "px";
  }

  bindPropertiesOptions(textarea: HTMLTextAreaElement | any) {
    if (this.selectedField)
      this.selectedField.properties.options = textarea.value?.split('\n');
  }
}
