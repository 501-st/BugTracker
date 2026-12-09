import {
  IconButton,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TableRow,
} from '@mui/material';
import { Pencil, Trash2 } from 'lucide-react';
import type { ReactNode } from 'react';
import { Loader, QueryError } from './QueryState';
import styles from './Workspace.module.css';

export const WorkspaceHeading = ({
  title,
  context,
  action,
}: {
  title: string;
  context?: ReactNode;
  action?: ReactNode;
}) => (
  <div className={styles.heading}>
    <div className={styles.headingText}>
      {context && <div className={styles.context}>{context}</div>}
      <div className={styles.title} role="heading" aria-level={1}>
        {title}
      </div>
    </div>
    {action}
  </div>
);

interface WorkspaceTableProps {
  title: string;
  columns: { label: string; width?: number | string }[];
  count: number;
  pending?: boolean;
  error?: string;
  onRetry?: () => void;
  empty: string;
  action?: ReactNode;
  children: ReactNode;
}

export const WorkspaceTable = ({
  title,
  columns,
  count,
  pending,
  error,
  onRetry,
  empty,
  action,
  children,
}: WorkspaceTableProps) => (
  <div className={styles.panel}>
    <div className={styles.panelHeader}>
      <div className={styles.panelLabel}>
        <div className={styles.panelTitle} role="heading" aria-level={2}>
          {title}
        </div>
        {!pending && !error && <span className={styles.count}>{count}</span>}
      </div>
      {action}
    </div>
    <TableContainer>
      <Table className={styles.table} aria-label={title}>
        <TableHead>
          <TableRow>
            {columns.map(({ label, width }) => (
              <TableCell key={label} style={{ width }}>
                {label}
              </TableCell>
            ))}
          </TableRow>
        </TableHead>
        <TableBody>
          {pending || error || count === 0 ? (
            <TableRow>
              <TableCell colSpan={columns.length} className={styles.stateCell}>
                {pending ? (
                  <Loader />
                ) : error ? (
                  <QueryError message={error} onRetry={onRetry} />
                ) : (
                  <div className={styles.empty}>{empty}</div>
                )}
              </TableCell>
            </TableRow>
          ) : (
            children
          )}
        </TableBody>
      </Table>
    </TableContainer>
  </div>
);

export const RowActions = ({
  item,
  onEdit,
  onRemove,
  editLabel = 'Изменить',
  removeLabel = 'Удалить',
}: {
  item: string;
  onEdit?: () => void;
  onRemove?: () => void;
  editLabel?: string;
  removeLabel?: string;
}) => (
  <div className={styles.actions}>
    {onEdit && (
      <IconButton
        size="small"
        title={editLabel}
        aria-label={`${editLabel}: ${item}`}
        onClick={onEdit}
      >
        <Pencil size={17} />
      </IconButton>
    )}
    {onRemove && (
      <IconButton
        size="small"
        color="error"
        title={removeLabel}
        aria-label={`${removeLabel}: ${item}`}
        onClick={onRemove}
      >
        <Trash2 size={17} />
      </IconButton>
    )}
  </div>
);
