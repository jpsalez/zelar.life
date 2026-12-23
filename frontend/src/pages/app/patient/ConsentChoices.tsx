import CheckRow from './CheckRow.tsx'

export type Choices = { aiProcessing: boolean; photos: boolean }

export default function ConsentChoices({
  choices,
  onChange,
}: {
  choices: Choices
  onChange: (choices: Choices) => void
}) {
  return (
    <>
      <CheckRow
        title="Assistente com IA (opcional)"
        text="Sem isso, o assistente fica desligado e o resto funciona"
        checked={choices.aiProcessing}
        onChange={(aiProcessing) => onChange({ ...choices, aiProcessing })}
      />
      <CheckRow
        title="Fotos (opcional)"
        text="Guardar fotos de receitas e do cuidado"
        checked={choices.photos}
        onChange={(photos) => onChange({ ...choices, photos })}
      />
    </>
  )
}
