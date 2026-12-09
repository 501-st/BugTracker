import clsx from 'clsx';
import type { TicketStatus } from '../../api/tickets';
import { statusLabels } from '../helpers/ticketLabels';
import styles from './TicketStatusBadge.module.css';

export const TicketStatusBadge = ({ status }: { status: TicketStatus }) => (
  <span className={clsx(styles.badge, styles[status])}>
    {statusLabels[status]}
  </span>
);
