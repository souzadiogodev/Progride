export function VideoReserva({ arquivo }: { arquivo: string }) {
  return <video src={`/animacoes/${arquivo}`} autoPlay muted loop playsInline style={{ width: '100%', height: '100%', objectFit: 'contain' }} />;
}
