import { Download } from 'lucide-react'
import { useCallback, useState } from 'react'
import { Link, Navigate } from 'react-router'
import {
  exportPatientData,
  getConsent,
  requestPatientDeletion,
  saveConsentChoices,
} from '../../../api/patient.ts'
import FormError from '../../../components/FormError.tsx'
import Sheet from '../../../components/Sheet.tsx'
import StatusMessage from '../../../components/StatusMessage.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import { saveFile } from '../../../utils/saveFile.ts'
import { useAppContext } from '../useAppContext.ts'
import ConsentChoices, { type Choices } from './ConsentChoices.tsx'
import DeletePatient from './DeletePatient.tsx'
import FileCard from './FileCard.tsx'
import fileStyles from './File.module.css'
import { formatDay } from './format.ts'
import PageHead from './PageHead.tsx'
import styles from './Patient.module.css'
import { useLoad } from './useLoad.ts'

const NO_CHOICES: Choices = { aiProcessing: false, photos: false }

export default function DataPage() {
  const { patient } = useAppContext()
  const canEdit = patient.role === 'responsible'
  // Embrulhado, porque o consentimento revogado é `null`.
  const load = useCallback(
    // Quem não organiza é levado à ficha: nem faz o pedido, que daria 403.
    async () => ({
      consent: canEdit ? await getConsent(patient.id) : null,
    }),
    [patient.id, canEdit],
  )
  const { data, failed, reload } = useLoad(load)
  const [draft, setDraft] = useState<Choices | null>(null)
  const [deleting, setDeleting] = useState(false)

  const save = useAction(async (choices: Choices) => {
    await saveConsentChoices(patient.id, choices)
    setDraft(null)
    reload()
  })
  const download = useAction(async () => {
    await saveFile(
      await exportPatientData(patient.id),
      `dados-${patient.name.toLowerCase().replaceAll(' ', '-')}.json`,
    )
  })

  if (!canEdit) return <Navigate to="/ficha" replace />

  const head = (
    <>
      <Link to="/ficha" className={`text-action ${styles.back}`}>
        Voltar à ficha
      </Link>
      <PageHead title="Privacidade e dados" />
    </>
  )

  if (failed || !data) {
    return (
      <div className={styles.page}>
        {head}
        {failed ? (
          <StatusMessage
            kind="error"
            message="Não deu para carregar o consentimento."
            onRetry={reload}
          />
        ) : (
          <StatusMessage kind="loading" message="Carregando os dados…" />
        )}
      </div>
    )
  }

  const { consent } = data
  const { aiProcessing, photos } = draft ?? consent ?? NO_CHOICES
  const changed =
    consent !== null &&
    (aiProcessing !== consent.aiProcessing || photos !== consent.photos)
  const erasesPhotos = consent?.photos && !photos

  return (
    <div className={styles.page}>
      {head}
      {!consent && (
        <StatusMessage kind="empty" message="O consentimento foi revogado." />
      )}
      <div className={fileStyles.sections}>
        {consent && (
          <FileCard title="Consentimento">
            <div className={styles.step}>
              <p className={styles.soft}>
                {consent.givenByName} consentiu em {formatDay(consent.givenAt)}{' '}
                (texto {consent.version}). Guardamos dados de saúde, remédios,
                registros e contatos; dá para ver, corrigir e apagar.
              </p>
              <ConsentChoices
                choices={{ aiProcessing, photos }}
                onChange={setDraft}
              />
              {changed && (
                <>
                  {erasesPhotos && (
                    <p>Desmarcar apaga as fotos já enviadas. Isso não volta.</p>
                  )}
                  <FormError message={save.error} />
                  <button
                    type="button"
                    className="button"
                    disabled={save.pending}
                    onClick={() => save.run({ aiProcessing, photos })}
                  >
                    {erasesPhotos ? 'Apagar fotos e salvar' : 'Salvar'}
                  </button>
                  <button
                    type="button"
                    className="text-action"
                    onClick={() => setDraft(null)}
                  >
                    Voltar
                  </button>
                </>
              )}
            </div>
          </FileCard>
        )}

        <FileCard title="Seus dados">
          <button
            type="button"
            className={`button button-secondary ${fileStyles.today}`}
            disabled={download.pending}
            onClick={download.run}
          >
            <Download size={20} aria-hidden />
            Baixar todos os dados
          </button>
          <FormError message={download.error} />

          {!patient.deleteAt && (
            <button
              type="button"
              className="text-action"
              onClick={() => setDeleting(true)}
            >
              Excluir paciente
            </button>
          )}
        </FileCard>
      </div>
      <Sheet
        open={deleting}
        size="dialog"
        title={`Excluir ${patient.name}`}
        onClose={() => setDeleting(false)}
      >
        {deleting && (
          <DeletePatient
            name={patient.name}
            onDownload={download.run}
            onConfirm={async (confirmation) => {
              await requestPatientDeletion(patient.id, confirmation)
              setDeleting(false)
            }}
          />
        )}
      </Sheet>
    </div>
  )
}
