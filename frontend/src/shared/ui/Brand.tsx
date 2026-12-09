import { Bug } from 'lucide-react';
import styles from './ui.module.css';

export function Brand() {
  return (
    <div className={styles.brand}>
      <div className={styles.brandIcon}>
        <Bug size={20} aria-hidden="true" />
      </div>
      <div>BugTrack</div>
    </div>
  );
}
