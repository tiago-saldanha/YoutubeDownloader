using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using MudBlazor;
using YoutubeDownloader.Application.Interfaces;
using YoutubeDownloader.Application.Services;
using YoutubeDownloader.Domain.ViewModel;
using YoutubeDownloader.SharedUI.Models;

namespace YoutubeDownloader.SharedUI.Components.Pages
{
    public partial class Home : ComponentBase, IDisposable
    {
        [Inject] public IYoutubeAppService YoutubeAppService { get; set; } = default!;
        [Inject] public DownloadJobQueue Jobs { get; set; } = default!;
        [Inject] public AuthenticationStateProvider AuthenticationState { get; set; } = default!;
        [Inject] public NavigationManager Navigation { get; set; } = default!;
        [Inject] public ISnackbar Snackbar { get; set; } = default!;

        private readonly CancellationTokenSource _lifetime = new();
        private bool _isSearching;
        private (Guid OwnerId, Guid Id)? _activeJob;
        private readonly YoutubePageViewModel _viewModel = new();

        private bool _hasData;
        private string _selectedFormat = "mp4";
        private int _selectedHeight;

        private int _downloadPercent;
        private string _statusMessage = string.Empty;

        private IEnumerable<string> AvailableFormats => _viewModel.Options.Select(option => option.Format).Distinct();

        private IReadOnlyList<int> AvailableHeights => _viewModel.Options
            .Where(option => option.Format == _selectedFormat && option.Height.HasValue)
            .Select(option => option.Height.GetValueOrDefault())
            .ToArray();

        private DownloadOption SelectedOption => _viewModel.Options.First(option =>
            option.Format == _selectedFormat && (_selectedHeight == 0 || option.Height == _selectedHeight));

        private string _estimatedSize = string.Empty;

        private async Task Search(string url)
        {
            if (_isSearching || _activeJob.HasValue)
                return;

            if (string.IsNullOrWhiteSpace(url))
            {
                Snackbar.Add("Paste a valid URL", Severity.Warning);
                return;
            }

            _isSearching = true;
            _hasData = false;
            _viewModel.Url = url;
            _viewModel.ClearStreams();
            Snackbar.Add("Searching for video...", Severity.Info);

            try
            {
                await _viewModel.SearchAsync(YoutubeAppService, _lifetime.Token);

                _hasData = _viewModel.HasResults;

                if (_hasData)
                {
                    if (!AvailableFormats.Contains(_selectedFormat))
                        _selectedFormat = AvailableFormats.First();
                    _selectedHeight = 0;
                    CalculateEstimatedSize();
                }
                else
                {
                    Snackbar.Add("No video found for this URL.", Severity.Warning);
                }
            }
            catch (OperationCanceledException)
            {
                // Navigation stops this component's search.
            }
            catch (Exception ex)
            {
                Snackbar.Add($"Error: {ex.Message}", Severity.Error);
            }
            finally
            {
                _isSearching = false;
                await InvokeAsync(StateHasChanged);
            }
        }

        private async Task Download()
        {
            if (!_viewModel.HasResults || _activeJob.HasValue)
                return;

            var command = _viewModel.GetDownloadCommand(SelectedOption);
            var cancellationToken = _lifetime.Token;
            var user = (await AuthenticationState.GetAuthenticationStateAsync()).User;
            if (cancellationToken.IsCancellationRequested)
                return;

            if (!Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var ownerId))
            {
                Snackbar.Add("Reload the page to start a download session.", Severity.Warning);
                return;
            }

            var admission = Jobs.Enqueue(ownerId, command, out var job);
            if (admission != DownloadJobQueue.Admission.Accepted)
            {
                Snackbar.Add(admission == DownloadJobQueue.Admission.SessionLimit
                    ? "This session has too many active jobs."
                    : "The download could not be queued. Try again.", Severity.Warning);
                return;
            }

            var id = job!.Id;
            _activeJob = (ownerId, id);
            try
            {
                while (Jobs.Get(ownerId, id) is { } current)
                {
                    _downloadPercent = current.Progress;
                    _statusMessage = current.State switch
                    {
                        DownloadJobQueue.State.Queued => "Waiting for a download slot...",
                        DownloadJobQueue.State.Canceling => "Canceling download...",
                        _ => $"Downloading {current.Format.ToUpperInvariant()} {current.Progress}%"
                    };

                    if (current.FinishedAt.HasValue)
                    {
                        if (current.DownloadId is { } downloadId)
                            Navigation.NavigateTo($"/api/download/{downloadId}", true);
                        else
                            Snackbar.Add(current.Error ?? "Download canceled.", Severity.Info);
                        return;
                    }

                    await InvokeAsync(StateHasChanged);
                    await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // The worker owns the job after admission, even if the circuit closes.
            }
            finally
            {
                _activeJob = null;
            }
        }

        private void CalculateEstimatedSize()
        {
            if (!_viewModel.HasResults)
                return;

            _estimatedSize = $"~{SelectedOption.EstimatedInputSize:F1} MB source";
        }

        private void OnFormatChanged(string format)
        {
            _selectedFormat = format;
            _selectedHeight = 0;
            CalculateEstimatedSize();
        }

        private void OnQualityChanged(int height)
        {
            _selectedHeight = height;
            CalculateEstimatedSize();
        }

        private void Cancel()
        {
            if (_activeJob is { } job)
                Jobs.Cancel(job.OwnerId, job.Id);
        }

        public void Dispose()
        {
            _lifetime.Cancel();
            _lifetime.Dispose();
        }
    }
}
