import { Alert } from '@mui/material';
import { useMutation, useQuery } from '@tanstack/react-query';
import clsx from 'clsx';
import {
  ClipboardList,
  Code2,
  FolderKanban,
  ListChecks,
  LogOut,
  Ticket,
  Users,
  UsersRound,
} from 'lucide-react';
import {
  Link,
  Navigate,
  NavLink,
  Outlet,
  useMatch,
  useNavigate,
} from 'react-router-dom';
import { logout, sessionQuery, SystemRole } from '../../api/auth';
import { membersQuery } from '../../api/members';
import { projectsQuery } from '../../api/projects';
import { updateSession } from '../../application/queryClient';
import { roleLabels } from '../../shared/helpers/projectRoles';
import { Brand } from '../../shared/ui/Brand';
import { Button } from '../../shared/ui/Button';
import { Loader, QueryError } from '../../shared/ui/QueryState';
import { Select } from '../../shared/ui/Select';
import styles from './AuthorizedLayout.module.css';

export const AuthorizedLayout = () => {
  const session = useQuery(sessionQuery);
  const projectId = useMatch('/projects/:projectId/*')?.params.projectId;
  const projects = useQuery({
    ...projectsQuery,
    enabled: Boolean(session.data && projectId),
  });
  const active = projects.data?.find(({ id }) => id === projectId);
  const members = useQuery({
    ...membersQuery(active?.id ?? ''),
    enabled: Boolean(active),
  });
  const navigate = useNavigate();
  const signOut = useMutation({
    mutationFn: logout,
    onSuccess: () => updateSession(null),
  });

  if (session.isPending)
    return (
      <div className={styles.session}>
        <Loader />
      </div>
    );
  if (session.isError) {
    return (
      <div className={styles.session}>
        <QueryError
          message="Не удалось проверить вход."
          onRetry={() => void session.refetch()}
        />
      </div>
    );
  }
  if (!session.data) return <Navigate to="/login" replace />;

  const user = session.data;
  const role =
    active && members.data?.find(({ userId }) => userId === user.id)?.role;
  const admin = user.roles.includes(SystemRole.Admin);
  const roleLabel = role
    ? roleLabels[role]
    : admin
      ? 'Администратор'
      : undefined;
  const projectLinks = [
    { key: 'tickets', label: 'Тикеты', Icon: Ticket },
    { key: 'my-tasks', label: 'Мои задачи', Icon: ListChecks },
    { key: 'fix-plan', label: 'План исправлений', Icon: ClipboardList },
    { key: 'software', label: 'ПО проекта', Icon: Code2 },
    { key: 'members', label: 'Участники', Icon: UsersRound },
  ];
  const navClass = ({ isActive }: { isActive: boolean }) =>
    clsx(styles.navLink, isActive && styles.active);
  const initials = user.fullName
    .trim()
    .split(/\s+/)
    .slice(0, 2)
    .map((part) => part[0])
    .join('')
    .toUpperCase();

  return (
    <div className={styles.layout}>
      <div className={styles.sidebar}>
        <NavLink
          to="/projects"
          aria-label="BugTrack: проекты"
          className={styles.logo}
        >
          <Brand />
        </NavLink>
        {active && (
          <div className={styles.activeProject}>
            <div>{active.name}</div>
            {roleLabel && (
              <div className={styles.accountRole}>
                Роль: {roleLabel.toLowerCase()}
              </div>
            )}
          </div>
        )}
        <div
          className={styles.navigation}
          role="navigation"
          aria-label="Рабочая область"
        >
          <NavLink end to="/projects" className={navClass}>
            <FolderKanban size={18} aria-hidden="true" />{' '}
            {admin ? 'Все проекты' : 'Проекты'}
          </NavLink>
          {active &&
            projectLinks.map(({ key, label, Icon }) => (
              <NavLink
                key={key}
                to={`/projects/${active.id}/${key}`}
                className={navClass}
              >
                <Icon size={18} aria-hidden="true" /> {label}
              </NavLink>
            ))}
          {admin && (
            <NavLink to="/users" className={navClass}>
              <Users size={18} aria-hidden="true" /> Пользователи
            </NavLink>
          )}
        </div>
      </div>
      <div className={styles.workspace}>
        <div className={styles.topbar}>
          {active && (
            <div className={styles.projectSwitch}>
              <Select
                id="active-project"
                label="Активный проект"
                value={active.id}
                options={(projects.data ?? []).map(({ id, name }) => ({
                  value: id,
                  label: name,
                }))}
                onChange={(event) =>
                  void navigate(`/projects/${event.target.value}/tickets`)
                }
              />
            </div>
          )}
          <Link
            to="/profile"
            className={styles.account}
            aria-label="Мой профиль"
            title="Мой профиль"
          >
            <div className={styles.avatar} aria-hidden="true">
              {initials}
            </div>
            <div>
              <div className={styles.name}>{user.fullName}</div>
              {roleLabel && (
                <div className={styles.accountRole}>{roleLabel}</div>
              )}
            </div>
          </Link>
          <Button
            variant="outlined"
            title="Выйти"
            aria-label="Выйти"
            className={styles.signOut}
            loading={signOut.isPending}
            onClick={() => signOut.mutate()}
          >
            <LogOut size={17} aria-hidden="true" />
            Выйти
          </Button>
        </div>
        <div className={styles.content}>
          {signOut.isError && (
            <Alert severity="error">
              Не удалось выйти. Попробуйте ещё раз.
            </Alert>
          )}
          <Outlet context={user} />
        </div>
      </div>
    </div>
  );
};
