export interface ViewModelDescriptor extends ComplexModelDescriptor {
    projectId: number;
    title: String | null;
    operations: FormOperationDescriptor[];
  }
  
  export interface ComplexModelDescriptor {
    name: String;
    fields: FieldDescriptor[];
  }
  
  export interface FieldDescriptor {
    name: String;
    type: FieldType;
    properties: FieldProperties;
    defaultLabel: String | null;
  }
  
  export interface FieldType {
    controlType: ControlType | null;
    complexType: ComplexModelDescriptor | null;
  }
  
  export interface FieldProperties {
    dateTimeType: DateTimeType | null;
    numberType: NumberType | null;
    options: String[] | null;
  }
  
  export interface FormOperationDescriptor {
    name: String | null;
    operation: Operation;
    defaultLabel: String | null;
    confirmationMessage: String | null;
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
  