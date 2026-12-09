import { MenuItem } from '@mui/material';
import type { TextFieldProps } from '@mui/material';
import { Input } from './Input';

type SelectProps = TextFieldProps & {
  options: { value: string; label: string }[];
};

export function Select({ options, ...props }: SelectProps) {
  return (
    <Input {...props} select>
      {options.map(({ value, label }) => (
        <MenuItem value={value} key={value}>
          {label}
        </MenuItem>
      ))}
    </Input>
  );
}
