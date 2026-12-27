using System.Windows.Input;

namespace SqlConnnectedLite.ViewModels;

public sealed class AsyncCommand : ICommand
{
    private readonly Func<Task> _execute;
    private readonly Func<bool> _canExecute;
    private readonly Action<Exception> _onError;

    public AsyncCommand(Func<Task> execute, Func<bool> canExecute, Action<Exception> onError)
    {
        _execute = execute;
        _canExecute = canExecute;
        _onError = onError;
    }

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => _canExecute();

    public async void Execute(object? parameter)
    {
        try
        {
            await _execute();
        }
        catch (Exception exception)
        {
            _onError(exception);
        }
    }

    public void Refresh() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
