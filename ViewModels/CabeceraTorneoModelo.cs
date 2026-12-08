using FairPlay.Models;

namespace FairPlay.ViewModels;

/// <summary>Datos de _CabeceraTorneo: solo necesita el torneo (el parcial calcula lo demás).</summary>
public sealed record CabeceraTorneoModelo(Torneo Torneo);
