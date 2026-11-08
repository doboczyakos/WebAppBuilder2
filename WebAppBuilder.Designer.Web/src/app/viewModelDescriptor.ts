export interface ViewModelDescriptor extends ComplexModelDescriptor {
  projectId: number;
  title: string | null;
  operations: FormOperationDescriptor[];
}

export interface ComplexModelDescriptor {
  name: string;
  fields: FieldDescriptor[];
}

export interface FieldDescriptor {
  name: string;
  originalName?: string;
  type: FieldType;
  properties: FieldProperties;
  defaultLabel: string | null;
}

export interface FieldType {
  controlType: ControlType | null;
  complexType: ComplexModelDescriptor | null;
}

export interface FieldProperties {
  dateTimeType: DateTimeType | null;
  numberType: NumberType | null;
  options: string[] | null;
}

export interface FormOperationDescriptor {
  name: string | null;
  operation: Operation;
  defaultLabel: string | null;
  confirmationMessage: string | null;
}

export enum ControlType {
  TextBox,
  TextArea,
  Password,
  NumericTextBox,
  Date,
  DateTime,
  Time,
  Duration,
  DropDownList,
  RadioButtons,
  CheckBox
}

export enum DateTimeType {
  Local,
  TimeZoneDependent
}

export enum NumberType {
  Float,
  Double,
  Decimal,
  SByte,
  Short,
  Int,
  Long,
  Byte,
  UShort,
  UInt,
  ULong
}

export enum Operation {
  Save,
  Cancel,
  Custom
}
