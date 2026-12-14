/*global angular confirm*/
(function () {
    angular
        .module('simplAdmin.catalog')
        .controller('ProductListCtrl', ['productService', 'translateService', '$window', ProductListCtrl]);

    function ProductListCtrl(productService, translateService, $window) {
        var vm = this;
        vm.tableStateRef = {};
        vm.translate = translateService;
        vm.products = [];
        vm.enableCultures = $window.Global_EnableCultures;
        vm.pageSizeOptions = [10, 20, 50, 100];
        vm.pageSize = 10;
        vm.currentPage = 1;
        vm.totalPages = 1;
        vm.totalItems = 0;
        vm.paginationPages = [1];

        function buildPagination(currentPage, totalPages) {
            if (totalPages <= 7) {
                var simplePages = [];
                for (var i = 1; i <= totalPages; i++) {
                    simplePages.push(i);
                }
                return simplePages;
            }

            if (currentPage <= 4) {
                return [1, 2, 3, 4, 5, '...', totalPages];
            }

            if (currentPage >= totalPages - 3) {
                return [1, '...', totalPages - 4, totalPages - 3, totalPages - 2, totalPages - 1, totalPages];
            }

            return [1, '...', currentPage - 1, currentPage, currentPage + 1, '...', totalPages];
        }

        vm.getShowingStart = function getShowingStart() {
            if (!vm.totalItems) {
                return 0;
            }
            return (vm.currentPage - 1) * vm.pageSize + 1;
        };

        vm.getShowingEnd = function getShowingEnd() {
            if (!vm.totalItems) {
                return 0;
            }
            return Math.min(vm.currentPage * vm.pageSize, vm.totalItems);
        };

        vm.getProducts = function getProducts(tableState) {
            vm.tableStateRef = tableState;
            if (!tableState.pagination) {
                tableState.pagination = {};
            }
            if (!tableState.pagination.number) {
                tableState.pagination.number = vm.pageSize;
            }
            if (tableState.pagination.start === undefined) {
                tableState.pagination.start = 0;
            }

            vm.isLoading = true;
            productService.getProducts(tableState).then(function (result) {
                vm.products = result.data.items;
                tableState.pagination.numberOfPages = result.data.numberOfPages;
                tableState.pagination.totalItemCount = result.data.totalRecord;

                vm.totalItems = result.data.totalRecord || 0;
                vm.totalPages = Math.max(1, result.data.numberOfPages || 1);
                vm.currentPage = Math.min(
                    vm.totalPages,
                    Math.floor((tableState.pagination.start || 0) / vm.pageSize) + 1
                );
                vm.paginationPages = buildPagination(vm.currentPage, vm.totalPages);
                vm.isLoading = false;
            });
        };

        vm.goToPage = function goToPage(page) {
            if (typeof page !== 'number' || page < 1 || page > vm.totalPages || page === vm.currentPage || vm.isLoading) {
                return;
            }
            vm.tableStateRef.pagination.start = (page - 1) * vm.pageSize;
            vm.tableStateRef.pagination.number = vm.pageSize;
            vm.getProducts(vm.tableStateRef);
        };

        vm.onPageSizeChange = function onPageSizeChange() {
            vm.pageSize = parseInt(vm.pageSize, 10) || 10;
            if (!vm.tableStateRef.pagination) {
                vm.tableStateRef.pagination = {};
            }
            vm.tableStateRef.pagination.start = 0;
            vm.tableStateRef.pagination.number = vm.pageSize;
            vm.getProducts(vm.tableStateRef);
        };

        vm.changeStatus = function changeStatus(product) {
            productService.changeStatus(product).then(function () {
                product.isPublished = !product.isPublished;
            });
        };

        vm.toggleVariants = function toggleVariants(product) {
            product.showVariants = !product.showVariants;
            if (product.showVariants && !product.variations) {
                product.loadingVariants = true;
                productService.getProduct(product.id).then(function (result) {
                    product.variations = result.data.variations || [];
                    product.loadingVariants = false;
                }, function () {
                    product.loadingVariants = false;
                    toastr.error('Failed to load variants');
                });
            }
        };

        vm.deleteProduct = function deleteProduct(product) {
            bootbox.confirm('Are you sure you want to delete this product: ' + simplUtil.escapeHtml(product.name), function (result) {
                if (result) {
                    productService.deleteProduct(product)
                       .then(function () {
                           vm.getProducts(vm.tableStateRef);
                           toastr.success(product.name + ' has been deleted');
                       })
                        .catch(function (response) {
                            toastr.error(response.data.error);
                       });
                }
            });
        };
    }
})();
