namespace Cobranca.Domain;

/// <summary>RN-03</summary>
public enum StatusAssinatura { EmTeste, Ativa, Atrasada, Cancelada }

public enum PerfilUsuario { Dono, Vendedor }

/// <summary>RN-20</summary>
public enum FrequenciaParcelas { Semanal, Quinzenal, Mensal }

/// <summary>RN-24 e RN-53</summary>
public enum StatusVenda { Ativa, Quitada, Devolvida }

/// <summary>RN-27</summary>
public enum StatusParcela { Aberta, Parcial, Paga }
