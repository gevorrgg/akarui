import { useId, type ReactNode } from 'react';
import { useVoice } from '../app/AppContext.tsx';
import { Icon, type IconName } from './Icon.tsx';

interface Choice<Value> {
  value: Value;
  label: string;
}

interface SegmentedControlProps<Value> {
  label: string;
  choices: Choice<Value>[];
  value: Value;
  onChange: (value: Value) => void;
}

export function SegmentedControl<Value extends string | number>({ label, choices, value, onChange }: SegmentedControlProps<Value>) {
  return (
    <div className="segmented" role="group" aria-label={label}>
      {choices.map(choice => (
        <button key={choice.value} type="button" aria-pressed={choice.value === value} onClick={() => onChange(choice.value)}>
          {choice.label}
        </button>
      ))}
    </div>
  );
}

interface SwitchProps {
  label: string;
  isOn: boolean;
  onChange: (isOn: boolean) => void;
}

export function Switch({ label, isOn, onChange }: SwitchProps) {
  return (
    <button type="button" className="switch" role="switch" aria-checked={isOn} aria-label={label} onClick={() => onChange(!isOn)}>
      <span />
    </button>
  );
}

interface SettingRowProps {
  title: string;
  description?: string;
  children: ReactNode;
  /** Puts wide controls below the text. */
  isStacked?: boolean;
}

export function SettingRow({ title, description, children, isStacked = false }: SettingRowProps) {
  return (
    <div className={isStacked ? 'setting-row stacked' : 'setting-row'}>
      <div className="setting-text">
        <span>{title}</span>
        {description && <small>{description}</small>}
      </div>
      {children}
    </div>
  );
}

export function SwitchRow({ title, description, isOn, onChange }: Omit<SwitchProps, 'label'> & { title: string; description?: string }) {
  return (
    <SettingRow title={title} description={description}>
      <Switch label={title} isOn={isOn} onChange={onChange} />
    </SettingRow>
  );
}

interface SliderRowProps {
  title: string;
  description?: string;
  value: number;
  minimum: number;
  maximum: number;
  step?: number;
  formatValue?: (value: number) => string;
  onChange: (value: number) => void;
}

export function SliderRow({ title, description, value, minimum, maximum, step = 1, formatValue = String, onChange }: SliderRowProps) {
  const inputId = useId();
  const filledShare = (value - minimum) / (maximum - minimum);

  return (
    <div className="setting-row stacked">
      <div className="slider-heading">
        <label htmlFor={inputId}>{title}</label>
        <output htmlFor={inputId}>{formatValue(value)}</output>
      </div>
      {description && <small>{description}</small>}
      <input
        id={inputId}
        type="range"
        min={minimum}
        max={maximum}
        step={step}
        value={value}
        style={{ '--share': `${filledShare * 100}%` } as React.CSSProperties}
        onChange={event => onChange(Number(event.target.value))}
      />
    </div>
  );
}

interface SelectRowProps<Value> {
  title: string;
  description?: string;
  value: Value;
  choices: Choice<Value>[];
  onChange: (value: Value) => void;
}

export function SelectRow<Value extends string>({ title, description, value, choices, onChange }: SelectRowProps<Value>) {
  return (
    <SettingRow title={title} description={description}>
      <select aria-label={title} value={value} onChange={event => onChange(event.target.value as Value)}>
        {choices.map(choice => <option key={choice.value} value={choice.value}>{choice.label}</option>)}
      </select>
    </SettingRow>
  );
}

interface ChipGroupProps<Value> {
  label: string;
  choices: Choice<Value>[];
  selected: Value[];
  onChange: (selected: Value[]) => void;
}

/** Several can be chosen, but never none. */
export function ChipGroup<Value extends string | number>({ label, choices, selected, onChange }: ChipGroupProps<Value>) {
  function toggle(value: Value) {
    const isSelected = selected.includes(value);
    const updated = isSelected ? selected.filter(other => other !== value) : [...selected, value];

    if (updated.length > 0) {
      onChange(updated);
    }
  }

  return (
    <div className="chips" role="group" aria-label={label}>
      {choices.map(choice => (
        <button key={choice.value} type="button" className="chip" aria-pressed={selected.includes(choice.value)} onClick={() => toggle(choice.value)}>
          {choice.label}
        </button>
      ))}
    </div>
  );
}

interface IconButtonProps {
  icon: IconName;
  label: string;
  onClick: () => void;
}

export function IconButton({ icon, label, onClick }: IconButtonProps) {
  return (
    <button type="button" className="icon-button" aria-label={label} title={label} onClick={onClick}>
      <Icon name={icon} />
    </button>
  );
}

/** Not shown when the device has no Japanese voice: a silent button would only confuse. */
export function SpeakerButton({ text, label }: { text: string; label: string }) {
  const voice = useVoice();

  if (!voice.isAvailable) {
    return null;
  }

  return <IconButton icon="speaker" label={label} onClick={() => voice.say(text)} />;
}

export function Section({ title, action, children }: { title: string; action?: ReactNode; children: ReactNode }) {
  return (
    <section className="section">
      <header>
        <h2>{title}</h2>
        {action}
      </header>
      {children}
    </section>
  );
}
