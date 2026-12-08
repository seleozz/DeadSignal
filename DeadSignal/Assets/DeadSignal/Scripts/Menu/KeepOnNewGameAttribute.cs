using System;

namespace DeadSignal
{
    /// <summary>
    /// Помечает статический класс, чьё состояние НЕ сбрасывается при «Новой игре» из меню
    /// (настройки, звуки и шрифты меню). Остальные статики со сбросом на SubsystemRegistration
    /// <see cref="GameFlow.ResetSession"/> обнуляет сам — как при новом запуске игры.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class KeepOnNewGameAttribute : Attribute
    {
    }
}
