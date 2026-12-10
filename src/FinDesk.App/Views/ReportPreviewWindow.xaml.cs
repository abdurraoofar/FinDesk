using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace FinDesk.App.Views;

public partial class ReportPreviewWindow : Window
{
    private readonly FlowDocument _document;

    public ReportPreviewWindow(FlowDocument document)
    {
        InitializeComponent();
        _document = document;
        DocViewer.Document = document;
    }

    private void OnPrintClick(object sender, RoutedEventArgs e)
    {
        var dialog = new PrintDialog();
        if (dialog.ShowDialog() == true)
        {
            _document.PageWidth = dialog.PrintableAreaWidth;
            _document.PageHeight = dialog.PrintableAreaHeight;
            dialog.PrintDocument(((IDocumentPaginatorSource)_document).DocumentPaginator, "FinDesk Financial Report");
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
}
