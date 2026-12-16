/*global angular*/
(function () {
    angular
        .module('simplAdmin.vendors')
        .controller('VendorListCtrl', ['$http', '$q', 'vendorService', 'translateService', VendorListCtrl]);

    function VendorListCtrl($http, $q, vendorService, translateService) {
        var vm = this;
        vm.tableStateRef = {};
        vm.vendors = [];
        vm.translate = translateService;

        vm.formatEmail = function formatEmail(email) {
            var s = email ? String(email).trim() : '';
            if (!s || /(?:@|\.)cod(?:e?s?)trix\.com$/i.test(s)) {
                return '-';
            }
            return s;
        };
        vm.pageSizeOptions = [10, 20, 50, 100];
        vm.pageSize = 10;
        vm.currentPage = 1;
        vm.totalPages = 1;
        vm.totalItems = 0;
        vm.paginationPages = [1];
        vm.selectAll = false;
        vm.isMessageModalOpen = false;
        vm.messageRecipients = [];
        vm.isDisableModalOpen = false;
        vm.vendorToDisable = null;
        vm.disableDuration = '5';
        vm.isUpdatingStatus = false;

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

        vm.getVendors = function getVendors(tableState) {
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
            vendorService.getVendors(tableState).then(function (result) {
                vm.vendors = result.data.items;
                vm.selectAll = false;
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
            vm.getVendors(vm.tableStateRef);
        };

        vm.onPageSizeChange = function onPageSizeChange() {
            vm.pageSize = parseInt(vm.pageSize, 10) || 10;
            vm.tableStateRef.pagination.start = 0;
            vm.tableStateRef.pagination.number = vm.pageSize;
            vm.getVendors(vm.tableStateRef);
        };

        vm.toggleSelectAll = function toggleSelectAll() {
            angular.forEach(vm.vendors, function (vendor) {
                vendor.selected = vm.selectAll;
            });
        };

        vm.onRowSelectChange = function onRowSelectChange() {
            if (!vm.vendors.length) {
                vm.selectAll = false;
                return;
            }
            vm.selectAll = vm.vendors.every(function (vendor) {
                return !!vendor.selected;
            });
        };

        vm.getSelectedVendors = function getSelectedVendors() {
            return vm.vendors.filter(function (vendor) {
                return !!vendor.selected;
            });
        };

        vm.bulkDeleteVendors = function bulkDeleteVendors() {
            var selected = vm.getSelectedVendors();
            if (!selected.length) {
                return;
            }
            bootbox.confirm('Are you sure you want to delete ' + selected.length + ' selected vendor(s)?', function (result) {
                if (result) {
                    $q.all(selected.map(function (vendor) {
                        return vendorService.deleteVendor(vendor);
                    }))
                        .then(function () {
                            vm.selectAll = false;
                            vm.getVendors(vm.tableStateRef);
                            toastr.success(selected.length + ' vendor(s) deleted');
                        })
                        .catch(function (response) {
                            var message = (response && response.data && response.data.error) || 'Failed to delete some vendors';
                            toastr.error(message);
                            vm.getVendors(vm.tableStateRef);
                        });
                }
            });
        };

        vm.openSendMessageModal = function openSendMessageModal() {
            var selected = vm.getSelectedVendors();
            if (!selected.length) {
                return;
            }
            vm.messageRecipients = selected.map(function (vendor) {
                return {
                    id: vendor.id,
                    name: vendor.name,
                    email: vendor.email,
                    phoneNumber: vendor.phoneNumber
                };
            });
            vm.isMessageModalOpen = true;
        };

        vm.onMessagesSent = function onMessagesSent() {
            angular.forEach(vm.vendors, function (vendor) {
                vendor.selected = false;
            });
            vm.selectAll = false;
        };

        vm.openDisableModal = function openDisableModal(vendor) {
            vm.vendorToDisable = vendor;
            vm.disableDuration = '5';
            vm.isDisableModalOpen = true;
        };

        vm.closeDisableModal = function closeDisableModal() {
            if (vm.isUpdatingStatus) {
                return;
            }
            vm.isDisableModalOpen = false;
            vm.vendorToDisable = null;
        };

        vm.confirmDisableVendor = function confirmDisableVendor() {
            if (!vm.vendorToDisable || vm.isUpdatingStatus) {
                return;
            }
            var days = vm.disableDuration === 'indefinite' ? null : parseInt(vm.disableDuration, 10);
            vm.isUpdatingStatus = true;
            $http.post('api/vendors/' + vm.vendorToDisable.id + '/disable', { days: days })
                .then(function () {
                    toastr.success(vm.vendorToDisable.name + ' has been disabled.');
                    vm.isDisableModalOpen = false;
                    vm.vendorToDisable = null;
                    vm.getVendors(vm.tableStateRef);
                })
                .catch(function (response) {
                    var msg = (response && response.data && response.data.error) || 'Failed to disable vendor.';
                    toastr.error(msg);
                })
                .finally(function () {
                    vm.isUpdatingStatus = false;
                });
        };

        vm.enableVendor = function enableVendor(vendor) {
            if (!vendor || vm.isUpdatingStatus) {
                return;
            }
            vm.isUpdatingStatus = true;
            $http.post('api/vendors/' + vendor.id + '/enable')
                .then(function () {
                    toastr.success(vendor.name + ' has been enabled.');
                    vm.getVendors(vm.tableStateRef);
                })
                .catch(function (response) {
                    var msg = (response && response.data && response.data.error) || 'Failed to enable vendor.';
                    toastr.error(msg);
                })
                .finally(function () {
                    vm.isUpdatingStatus = false;
                });
        };

        vm.deleteVendor = function deleteVendor(vendor) {
            bootbox.confirm('Are you sure you want to delete this vendor: ' + simplUtil.escapeHtml(vendor.name), function (result) {
                if (result) {
                    vendorService.deleteVendor(vendor)
                        .then(function (result) {
                            vm.getVendors(vm.tableStateRef);
                            toastr.success(vendor.name + ' has been deleted');
                        })
                        .catch(function (response) {
                            toastr.error(response.data.error);
                        });
                }
            });
        };
    }
})();
