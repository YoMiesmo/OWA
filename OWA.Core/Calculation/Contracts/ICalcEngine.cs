// OWA.Core/Calculation/Contracts/ICalcEngine.cs
#nullable enable
namespace OWA.Core.Calculation.Contracts
{
    /// <summary>
    /// Contrato estable ABI=1 entre el Orquestador y el Motor de cálculo.
    /// </summary>
    public interface ICalcEngine
    {
        public const int ABI = 1;

        CalcOutput Compute(CalcInput input);
    }
}
