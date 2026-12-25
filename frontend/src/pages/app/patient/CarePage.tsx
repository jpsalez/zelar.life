import { ChevronRight, Phone } from 'lucide-react'
import { useCallback, useState } from 'react'
import {
  cancelInvitation,
  getUpcomingShifts,
  type Invitation,
  listInvitations,
  listMembers,
  resendInvitation,
} from '../../../api/people.ts'
import Avatar from '../../../components/Avatar.tsx'
import Sheet from '../../../components/Sheet.tsx'
import StatusMessage from '../../../components/StatusMessage.tsx'
import { initials } from '../../../utils/initials.ts'
import PlanActions from '../plan/PlanActions.tsx'
import PlanSection from '../plan/PlanSection.tsx'
import { useAppContext } from '../useAppContext.ts'
import { describeRoles, formatShift, telHref } from './format.ts'
import InvitationRow from './InvitationRow.tsx'
import Invite from './Invite.tsx'
import MemberDetail from './MemberDetail.tsx'
import PageHead from './PageHead.tsx'
import styles from './Patient.module.css'
import { useLoad } from './useLoad.ts'

const INVITE_LABEL = 'Convidar pessoa'

export default function CarePage() {
  const { patient } = useAppContext()
  const canEdit = patient.role === 'responsible'
  const [inviting, setInviting] = useState(false)
  const load = useCallback(
    () =>
      Promise.all([
        listMembers(patient.id),
        canEdit ? listInvitations(patient.id) : [],
        getUpcomingShifts(patient.id),
      ]).then(([members, invitations, shifts]) => ({
        members,
        invitations,
        shifts,
      })),
    [patient.id, canEdit],
  )
  const { data, failed, reload } = useLoad(load)
  const [selected, setSelected] = useState<string | null>(null)
  // Reenviar reabre o mesmo painel do convite pronto.
  const [resent, setResent] = useState<Invitation | null>(null)

  const head = (
    <PageHead
      title="Família e cuidadores"
      addLabel={canEdit ? INVITE_LABEL : undefined}
      onAdd={() => setInviting(true)}
    />
  )

  if (failed || !data) {
    return (
      <div className={styles.page}>
        {head}
        {failed ? (
          <StatusMessage
            kind="error"
            message="Não deu para carregar a equipe."
            onRetry={reload}
          />
        ) : (
          <StatusMessage kind="loading" message="Carregando a equipe…" />
        )}
      </div>
    )
  }

  const { members, invitations, shifts } = data
  const member = members.find(({ id }) => id === selected)

  function closeInvite() {
    setResent(null)
    setInviting(false)
  }

  return (
    <div className={styles.page}>
      {head}
      <PlanSection title={`Equipe de ${patient.name}`}>
        {members.map((person) => (
          <li key={person.id} className={styles.person}>
            <button
              type="button"
              className={styles.open}
              onClick={() => setSelected(person.id)}
            >
              <Avatar label={initials(person.name)} className={styles.avatar} />
              <span className={styles.personText}>
                <strong>
                  {person.name}
                  {person.isYou && ' (você)'}
                </strong>
                <span>
                  {person.relation} · {describeRoles(person.roles)}
                </span>
              </span>
              <ChevronRight size={20} aria-hidden />
            </button>
            {!person.isYou && (
              <a
                href={telHref(person.phone)}
                className={styles.call}
                aria-label={`Ligar para ${person.name}`}
              >
                <Phone size={20} aria-hidden />
              </a>
            )}
          </li>
        ))}
      </PlanSection>

      {members.length === 1 && canEdit && invitations.length === 0 && (
        <p className={styles.soft}>Convide quem ajuda no cuidado.</p>
      )}
      {invitations.length > 0 && (
        <PlanSection title="Convites esperando resposta">
          {invitations.map((invitation) => (
            <InvitationRow
              key={invitation.id}
              invitation={invitation}
              onResend={async () => {
                const sent = await resendInvitation(patient.id, invitation.id)
                reload()
                setResent(sent)
              }}
              onCancel={async () => {
                await cancelInvitation(patient.id, invitation.id)
                reload()
              }}
            />
          ))}
        </PlanSection>
      )}
      {!canEdit && (
        <p className={styles.soft}>
          Só o familiar responsável convida e remove pessoas.
        </p>
      )}

      <Sheet
        open={member !== undefined}
        title={member?.name ?? ''}
        onClose={() => setSelected(null)}
      >
        {member && (
          <MemberDetail
            key={member.id}
            member={member}
            team={members}
            // Cuidador não vê os plantões dos outros.
            shifts={(shifts[member.id] ?? []).map(formatShift)}
            showShifts={
              member.isYou || patient.roles.some((role) => role !== 'caregiver')
            }
            onChanged={() => {
              setSelected(null)
              reload()
            }}
          />
        )}
      </Sheet>

      <Sheet
        open={inviting || resent !== null}
        size="form"
        title="Convidar pessoa"
        onClose={closeInvite}
      >
        {(inviting || resent) && (
          <Invite invitation={resent} onCreated={reload} onDone={closeInvite} />
        )}
      </Sheet>
      {canEdit && (
        <PlanActions addLabel={INVITE_LABEL} onAdd={() => setInviting(true)} />
      )}
    </div>
  )
}
