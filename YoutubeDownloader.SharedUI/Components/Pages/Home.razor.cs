using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using MudBlazor;
using YoutubeDownloader.Application.Interfaces;
using YoutubeDownloader.Domain.ViewModel;
using YoutubeDownloader.SharedUI.Models;

namespace YoutubeDownloader.SharedUI.Components.Pages
{
    public partial class Home : ComponentBase, IDisposable
    {
        [Inject] public IYoutubeAppService YoutubeAppService { get; set; } = default!;
        [Inject] public AuthenticationStateProvider AuthenticationState { get; set; } = default!;
        [Inject] public NavigationManager Navigation { get; set; } = default!;
        [Inject] public ISnackbar Snackbar { get; set; } = default!;

        private CancellationTokenSource? _cancelationTokenSource;
        private readonly YoutubePageViewModel _viewModel = new();

        private bool _hasData;
        private string _selectedFormat = "mp4";
        private int _selectedHeight;

        private int _downloadPercent;
        private int _lastReportedPercent = -1;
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
            if (string.IsNullOrWhiteSpace(url))
            {
                Snackbar.Add("Paste a valid URL", Severity.Warning);
                return;
            }

            await PrepareSearchAsync(url);
            _cancelationTokenSource = new CancellationTokenSource();

            try
            {
                await _viewModel.SearchAsync(YoutubeAppService, _cancelationTokenSource.Token);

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
                Snackbar.Add("Searching canceled.", Severity.Error);
            }
            catch (Exception ex)
            {
                Snackbar.Add($"Error: {ex.Message}", Severity.Error);
            }
            finally
            {
                await CleanupAsync();
            }
        }

        private async Task PrepareSearchAsync(string url)
        {
            _hasData = false;

            _viewModel.Url = url;
            _viewModel.ClearStreams();

            await InvokeAsync(StateHasChanged);

            _cancelationTokenSource?.Cancel();
            _cancelationTokenSource?.Dispose();

            Snackbar.Add("Searching for video...", Severity.Info);
        }

        private async Task Download()
        {
            if (!_viewModel.HasResults)
                return;

            var command = _viewModel.GetDownloadCommand(SelectedOption);
            await PrepareDownloadAsync();
            _cancelationTokenSource = new CancellationTokenSource();

            try
            {
                var user = (await AuthenticationState.GetAuthenticationStateAsync()).User;
                if (!Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var ownerId))
                {
                    Snackbar.Add("Reload the page to start a download session.", Severity.Warning);
                    return;
                }

                var download = await YoutubeAppService.DownloadFileAsync(
                    command, ownerId, GetProgress(), _cancelationTokenSource.Token);

                Navigation.NavigateTo($"/api/download/{download.Id}", true);
                Snackbar.Add("Download ready!", Severity.Success);
            }
            catch (OperationCanceledException)
            {
                Snackbar.Add("Download canceled.", Severity.Error);
            }
            catch (Exception ex)
            {
                Snackbar.Add($"Error: {ex.Message}", Severity.Error);
            }
            finally
            {
                await CleanupAsync();
            }
        }

        private async Task PrepareDownloadAsync()
        {
            Snackbar.Add("Starting download...", Severity.Info);

            await InvokeAsync(StateHasChanged);
        }

        private async Task CleanupAsync()
        {
            _cancelationTokenSource?.Dispose();
            _cancelationTokenSource = null;

            await InvokeAsync(StateHasChanged);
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

        private Progress<double> GetProgress()
        {
            _downloadPercent = 0;
            _lastReportedPercent = -1;

            return new Progress<double>(p =>
            {
                var percent = (int)Math.Floor(p * 100);

                if (percent != _lastReportedPercent)
                {
                    _lastReportedPercent = percent;
                    _downloadPercent = percent;
                    _statusMessage = $"Downloading {_selectedFormat} {percent}%";

                    InvokeAsync(StateHasChanged);
                }
            });
        }

        private void Cancel()
        {
            _cancelationTokenSource?.Cancel();
        }

        public void Dispose()
        {
            _cancelationTokenSource?.Cancel();
            _cancelationTokenSource?.Dispose();
        }
    }
}