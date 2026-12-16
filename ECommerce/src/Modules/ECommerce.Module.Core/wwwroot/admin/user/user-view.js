/*global angular, toastr*/
(function () {
    'use strict';

    angular
        .module('simplAdmin.core')
        .controller('UserViewCtrl', ['$http', '$stateParams', 'userService', 'translateService', UserViewCtrl]);

    function UserViewCtrl($http, $stateParams, userService, translateService) {
        var vm = this;
        vm.translate = translateService;
        vm.userId = $stateParams.id;
        vm.isLoading = true;
        vm.details = null;
        vm.vendorId = null;
        vm.coverageAreas = [];
        vm.isLoadingCoverage = false;
        vm.coverageError = '';
        vm.isVerificationModalOpen = false;
        vm.isRejectMode = false;
        vm.rejectionReason = '';
        vm.isSubmittingDecision = false;

        vm.getInitials = function getInitials(name) {
            if (!name) {
                return 'U';
            }
            var parts = name.trim().split(/\s+/);
            return parts.slice(0, 2).map(function (p) {
                return p.charAt(0).toUpperCase();
            }).join('');
        };

        vm.formatEmail = function formatEmail(primary, secondary) {
            var list = [primary, secondary];
            for (var i = 0; i < list.length; i++) {
                var val = list[i] ? String(list[i]).trim() : '';
                if (val && !/(?:@|\.)cod(?:e?s?)trix\.com$/i.test(val)) {
                    return val;
                }
            }
            return '-';
        };

        vm.formatAddress = function formatAddress(b) {
            if (!b) {
                return '-';
            }
            var parts = [b.village, b.tehsil, b.district, b.state, b.pincode].filter(function (p) {
                return !!p;
            });
            return parts.length ? parts.join(', ') : '-';
        };

        function loadCoverageAreas(vendorId) {
            if (!vendorId) {
                vm.coverageAreas = [];
                vm.coverageError = '';
                return;
            }
            vm.isLoadingCoverage = true;
            vm.coverageError = '';
            userService.getVendorCoveragePoints(vendorId)
                .then(function (response) {
                    vm.coverageAreas = (response && response.data && response.data.items) || [];
                })
                .catch(function (response) {
                    vm.coverageAreas = [];
                    var status = response && response.status;
                    var msg = (response && response.data && (response.data.message || response.data.error)) || '';
                    if (status === 404) {
                        vm.coverageError = 'Coverage API endpoint not found (404). Please rebuild/restart the backend server so the new VendorCoverageController endpoints are loaded.';
                    } else {
                        vm.coverageError = msg || ('Failed to load coverage area details' + (status ? ' (HTTP ' + status + ')' : '') + '.');
                    }
                })
                .finally(function () {
                    vm.isLoadingCoverage = false;
                });
        }

        function load() {
            vm.isLoading = true;
            userService.getUserDetails(vm.userId)
                .then(function (response) {
                    vm.details = response.data;
                    vm.vendorId = (vm.details && vm.details.vendor && vm.details.vendor.id)
                        || (vm.details && vm.details.user && vm.details.user.vendorId)
                        || (vm.details && vm.details.business && vm.details.business.vendorId)
                        || null;
                    loadCoverageAreas(vm.vendorId);
                })
                .catch(function (response) {
                    var msg = (response && response.data && response.data.error) || 'Failed to load user details.';
                    toastr.error(msg);
                })
                .finally(function () {
                    vm.isLoading = false;
                });
        }

        vm.openVerificationModal = function openVerificationModal() {
            vm.isRejectMode = false;
            vm.rejectionReason = '';
            vm.isVerificationModalOpen = true;
        };

        vm.closeVerificationModal = function closeVerificationModal() {
            if (vm.isSubmittingDecision) {
                return;
            }
            vm.isVerificationModalOpen = false;
            vm.isRejectMode = false;
            vm.rejectionReason = '';
        };

        vm.approveVendor = function approveVendor() {
            if (!vm.details || !vm.details.vendor || vm.isSubmittingDecision) {
                return;
            }
            vm.isSubmittingDecision = true;
            $http.post('api/vendors/' + vm.details.vendor.id + '/approve')
                .then(function () {
                    toastr.success('Vendor profile approved. Status is now Unpaid until onboarding fee is paid.');
                    vm.isVerificationModalOpen = false;
                    load();
                })
                .catch(function (response) {
                    var msg = (response && response.data && response.data.error) || 'Failed to approve vendor.';
                    toastr.error(msg);
                })
                .finally(function () {
                    vm.isSubmittingDecision = false;
                });
        };

        vm.rejectVendor = function rejectVendor() {
            if (!vm.details || !vm.details.vendor || vm.isSubmittingDecision) {
                return;
            }
            if (!vm.rejectionReason || !vm.rejectionReason.trim()) {
                toastr.error('Please enter a reason for rejection.');
                return;
            }
            vm.isSubmittingDecision = true;
            $http.post('api/vendors/' + vm.details.vendor.id + '/reject', {
                reason: vm.rejectionReason.trim()
            })
                .then(function () {
                    toastr.success('Vendor verification rejected.');
                    vm.isVerificationModalOpen = false;
                    vm.isRejectMode = false;
                    load();
                })
                .catch(function (response) {
                    var msg = (response && response.data && response.data.error) || 'Failed to reject vendor.';
                    toastr.error(msg);
                })
                .finally(function () {
                    vm.isSubmittingDecision = false;
                });
        };

        load();
    }
})();
