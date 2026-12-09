import { createTheme } from '@mui/material/styles';

export const theme = createTheme({
  typography: { fontFamily: 'var(--font)' },
  palette: {
    primary: { main: '#2458e6' },
    error: { main: '#a32034' },
    text: { primary: '#162235', secondary: '#53657b' },
    divider: '#dce5f0',
  },
  shape: { borderRadius: 8 },
  components: {
    MuiButton: {
      defaultProps: { disableElevation: true },
      styleOverrides: { root: { textTransform: 'none', letterSpacing: 0 } },
    },
    MuiOutlinedInput: {
      styleOverrides: { notchedOutline: { borderColor: '#a8b7ca' } },
    },
  },
});
