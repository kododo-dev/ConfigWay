export interface Field {
  key: string;   // relative key
  name: string;
  type: 'String' | 'Bool' | 'Number' | 'Enum';
  value: string | null;
  defaultValue: string | null;
  isSensitive: boolean;
  hasOverride: boolean;
  description: string | null;
  options: EnumOption[] | null;
}

/** A member of an enum: its name, display name and numeric value; configuration accepts the name or the number. */
export interface EnumOption {
  value: string;
  label: string;
  number: string;
}

export interface Section {
  key: string;   // relative key
  name: string;
  sections: Section[];
  fields: Field[];
  arrays: ArrayField[];
  description: string | null;
}

export interface ArrayField {
  key: string;   // relative key
  name: string;
  description: string | null;
  isSimple: boolean;
  items: ArrayItem[];
  template: ArrayItem;
}

export interface ArrayItem {
  index: number;        // -1 for template
  isDeletable: boolean;
  // simple arrays:
  value: string | null;
  defaultValue: string | null;
  type: 'String' | 'Bool' | 'Number' | 'Enum' | null;
  /** Items of a collection marked as a password: the values come masked. */
  isSensitive: boolean;
  hasOverride: boolean;
  options: EnumOption[] | null;
  // complex arrays:
  fields: Field[];
  sections: Section[];
  arrays: ArrayField[];
}

export interface ValidationResult {
  errors: string[];
}

export interface Setting {
  key: string;
  value: string | null;
}
