// Transitional adapters keep existing forms working while their layouts are migrated.
import { Alert as MAlert, Button as MButton, Checkbox as MCheckbox, Loader, Paper as MPaper, TextInput } from '@mantine/core'
import { Children, createContext, isValidElement, useContext } from 'react'
import type { ChangeEvent, CSSProperties, FormEventHandler, ReactNode } from 'react'

type Common = { children?: ReactNode; className?: string; sx?: Record<string, unknown>; style?: CSSProperties; [key: string]: unknown }
type Change = { onChange?: (event: ChangeEvent<HTMLInputElement>) => void }
const css = (sx?: Record<string, unknown>): CSSProperties => ({ ...(sx?.flexWrap ? { flexWrap: sx.flexWrap as CSSProperties['flexWrap'] } : {}), ...(sx?.alignItems ? { alignItems: sx.alignItems as CSSProperties['alignItems'] } : {}), ...(sx?.p ? { padding: Number(sx.p) * 8 } : {}) })
export function Stack({ children, spacing = 2, direction, component, sx, onSubmit, ...props }: Common & { spacing?: number; direction?: string; component?: string; onSubmit?: FormEventHandler<HTMLElement> }) {
  const Tag = component === 'form' ? 'form' : 'div'
  return <Tag className={props.className as string} onSubmit={onSubmit} style={{ display: 'flex', flexDirection: direction === 'row' ? 'row' : 'column', gap: spacing * 8, ...css(sx) }}>{children}</Tag>
}
export function Box({ children, sx }: Common) { return <div style={css(sx)}>{children}</div> }
export function Paper({ children, sx, className }: Common) { return <MPaper className={className} withBorder p="md" style={css(sx)}>{children}</MPaper> }
export function Container({ children, maxWidth }: Common & { maxWidth?: string }) { return <main className={maxWidth === 'lg' ? 'portal-main' : 'login-content'}>{children}</main> }
export function Typography({ children, variant, component, color, sx }: Common & { variant?: string; component?: string; color?: string }) {
  const Tag = (component || (variant === 'h4' ? 'h1' : variant === 'h5' ? 'h2' : variant === 'h6' ? 'h3' : 'p')) as 'p'
  return <Tag className={`ui-text ${variant || ''}`} style={{ color: color === 'text.secondary' ? '#6c757d' : undefined, ...css(sx) }}>{children}</Tag>
}
export function Alert({ children, severity }: Common & { severity?: string }) { return <MAlert color={severity === 'error' ? 'red' : severity === 'warning' ? 'yellow' : severity === 'success' ? 'green' : 'blue'}>{children}</MAlert> }
export function Button({ children, variant, type, disabled, onClick, size }: Common & { variant?: string; type?: 'button' | 'submit'; disabled?: boolean; onClick?: () => void; size?: string }) { return <MButton type={type || 'button'} disabled={disabled} onClick={onClick} variant={variant === 'contained' ? 'filled' : variant === 'outlined' ? 'outline' : 'subtle'} size={size === 'large' ? 'md' : 'xs'}>{children}</MButton> }
export function TextField({ label, value, onChange, type, required, autoComplete, helperText, slotProps, disabled, multiline }: Common & Change & { label?: string; value?: string | number; type?: string; required?: boolean; autoComplete?: string; helperText?: string; slotProps?: { htmlInput?: Record<string, unknown> }; disabled?: boolean; multiline?: boolean }) {
  return <TextInput label={label} value={value ?? ''} onChange={onChange} type={type} required={required} autoComplete={autoComplete} description={helperText} disabled={disabled} {...slotProps?.htmlInput} data-multiline={multiline || undefined} />
}
export function Checkbox({ checked, onChange }: Common & Change & { checked?: boolean }) { return <MCheckbox checked={checked} onChange={onChange} /> }
export function FormControlLabel({ control, label }: Common & { control: ReactNode; label: ReactNode }) { return <label className="ui-checkbox">{control}<span>{label}</span></label> }
const RequiredControl = createContext(false)
export function FormControl({ children, required }: Common & { required?: boolean }) { return <RequiredControl.Provider value={!!required}><div className="ui-form-control">{children}</div></RequiredControl.Provider> }
export function InputLabel({ children, id }: Common & { id?: string }) { return <label className="ui-label" id={id}>{children}</label> }
export function Select({ children, value, onChange, labelId, required }: Common & { value?: string; onChange?: (event: ChangeEvent<HTMLSelectElement>) => void; labelId?: string; required?: boolean }) {
  const parentRequired = useContext(RequiredControl)
  const hasEmpty = Children.toArray(children).some(child => isValidElement<{ value?: string }>(child) && child.props.value === '')
  return <select className="mantine-Input-input ui-select" value={value} onChange={onChange} aria-labelledby={labelId} required={required || parentRequired}>{!hasEmpty && <option value="" hidden>Choose an option</option>}{children}</select>
}
export function MenuItem({ children, value }: Common & { value?: string | number }) { return <option value={value}>{children}</option> }
export function CircularProgress({ size = 24 }: Common & { size?: number }) { return <Loader size={size} /> }
export function Link({ children, href }: Common & { href?: string }) { return <a href={href}>{children}</a> }
export function TableContainer({ children }: Common) { return <div className="ui-table-container">{children}</div> }
export function Table({ children }: Common) { return <table className="ui-table">{children}</table> }
export function TableHead({ children }: Common) { return <thead>{children}</thead> }
export function TableBody({ children }: Common) { return <tbody>{children}</tbody> }
export function TableRow({ children }: Common) { return <tr>{children}</tr> }
export function TableCell({ children }: Common) { return <td>{children}</td> }
