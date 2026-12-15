/*global angular, toastr*/
(function () {
    'use strict';

    angular
        .module('simplAdmin.core')
        .controller('UserFullEditCtrl', ['$http', '$q', '$state', '$stateParams', 'Upload', 'userService', 'translateService', UserFullEditCtrl]);

    function UserFullEditCtrl($http, $q, $state, $stateParams, Upload, userService, translateService) {
        var vm = this;
        vm.translate = translateService;
        vm.userId = $stateParams.id;
        vm.isLoading = true;
        vm.isSaving = false;

        vm.roles = [];
        vm.vendors = [];
        vm.customerGroups = [];
        vm.statusOptions = ['Active', 'Unpaid', 'UnderVerification', 'Rejected', 'Disabled', 'Inactive'];

        vm.form = {
            user: { fullName: '', email: '', phoneNumber: '', vendorId: null, roleIds: [], customerGroupIds: [] },
            profile: { fullName: '', email: '', phone: '', age: null, gender: '', profilePic: '' },
            vendor: { name: '', email: '', status: 'Inactive', rejectionReason: '' },
            business: { shopName: '', ownerName: '', contactNumberPrimary: '', contactNumberAlternate: '', email: '', village: '', tehsil: '', district: '', state: '', pincode: '' },
            licensing: { gstNumber: '', panNumber: '', licenses: [] },
            operational: { yearsInBusiness: null, deliveryServiceAvailable: false, avgMonthlySalesVolume: '', serviceAreasText: '', companyTieupsText: '' },
            financial: { upiAvailable: false, creditFacility: false, sellingViaZiraat: false, bankDetails: [] },
            support: { advisorySupport: false, fieldStaffAvailable: false, fieldStaffCount: null, deliveryRange: null, computerAvailable: false, afterSalesService: '' }
        };

        vm.getInitials = function (name) {
            if (!name) return 'U';
            return name.trim().split(/\s+/).slice(0, 2).map(function (p) {
                return p.charAt(0).toUpperCase();
            }).join('');
        };

        vm.toggleRole = function (roleId) {
            var idx = vm.form.user.roleIds.indexOf(roleId);
            if (idx > -1) vm.form.user.roleIds.splice(idx, 1);
            else vm.form.user.roleIds.push(roleId);
        };

        vm.toggleCustomerGroup = function (groupId) {
            var idx = vm.form.user.customerGroupIds.indexOf(groupId);
            if (idx > -1) vm.form.user.customerGroupIds.splice(idx, 1);
            else vm.form.user.customerGroupIds.push(groupId);
        };

        vm.addLicense = function () {
            vm.form.licensing.licenses.push({
                id: 0,
                licenseType: '',
                licenseNumber: '',
                startDate: null,
                expiryDate: null,
                licenseDocument: { fileName: '', fileUrl: '' },
                additionalDocuments: []
            });
        };

        vm.removeLicense = function (index) {
            vm.form.licensing.licenses.splice(index, 1);
        };

        vm.addSupportingDoc = function (lic) {
            if (!lic.additionalDocuments) lic.additionalDocuments = [];
            lic.additionalDocuments.push({ documentType: '', fileName: '', fileUrl: '' });
        };

        vm.removeSupportingDoc = function (lic, index) {
            lic.additionalDocuments.splice(index, 1);
        };

        vm.addBank = function () {
            vm.form.financial.bankDetails.push({
                bankName: '',
                accountHolderName: '',
                accountNumber: '',
                ifscCode: '',
                branchName: '',
                isActive: true
            });
        };

        vm.removeBank = function (index) {
            vm.form.financial.bankDetails.splice(index, 1);
        };

        function uploadAdminFile(file, category) {
            return Upload.upload({
                url: 'api/FileUpload/upload',
                data: {
                    File: file,
                    UserType: 'supplier',
                    UserId: vm.userId,
                    FileCategory: category || 'documents'
                }
            }).then(function (resp) {
                var url = typeof resp.data === 'string'
                    ? resp.data
                    : (resp.data && (resp.data.fileUrl || resp.data.url)) || '';
                return url;
            });
        }

        vm.uploadProfilePic = function (file) {
            if (!file) return;
            uploadAdminFile(file, 'profile').then(function (url) {
                if (url) {
                    vm.form.profile.profilePic = url;
                    toastr.success('Profile picture uploaded.');
                } else {
                    toastr.error('Failed to upload profile picture.');
                }
            }).catch(function () {
                toastr.error('Failed to upload profile picture.');
            });
        };

        vm.uploadLicenseDoc = function (file, lic) {
            if (!file) return;
            uploadAdminFile(file, 'documents').then(function (url) {
                if (url) {
                    lic.licenseDocument = { fileName: file.name, fileUrl: url };
                    toastr.success('Licence document uploaded.');
                } else {
                    toastr.error('Failed to upload licence document.');
                }
            }).catch(function () {
                toastr.error('Failed to upload licence document.');
            });
        };

        vm.uploadAdditionalDoc = function (file, doc) {
            if (!file) return;
            uploadAdminFile(file, 'documents').then(function (url) {
                if (url) {
                    doc.fileName = file.name;
                    doc.fileUrl = url;
                    toastr.success('Supporting document uploaded.');
                } else {
                    toastr.error('Failed to upload supporting document.');
                }
            }).catch(function () {
                toastr.error('Failed to upload supporting document.');
            });
        };

        function parseDate(val) {
            return val ? new Date(val) : null;
        }

        function splitCsv(text) {
            if (!text) return [];
            return text.split(',').map(function (s) { return s.trim(); }).filter(function (s) { return !!s; });
        }

        vm.save = function () {
            if (vm.isSaving) return;
            vm.isSaving = true;

            var payload = {
                user: {
                    fullName: vm.form.user.fullName,
                    email: vm.form.user.email,
                    phoneNumber: vm.form.user.phoneNumber,
                    vendorId: vm.form.user.vendorId || null,
                    roleIds: vm.form.user.roleIds,
                    customerGroupIds: vm.form.user.customerGroupIds
                },
                profile: {
                    fullName: vm.form.user.fullName,
                    email: vm.form.user.email,
                    phone: vm.form.user.phoneNumber,
                    age: vm.form.profile.age ? parseInt(vm.form.profile.age, 10) : null,
                    gender: vm.form.profile.gender,
                    profilePic: vm.form.profile.profilePic
                },
                vendor: vm.form.user.vendorId ? {
                    name: vm.form.vendor.name,
                    email: vm.form.vendor.email,
                    status: vm.form.vendor.status,
                    rejectionReason: vm.form.vendor.rejectionReason
                } : null,
                business: vm.form.business,
                licensing: {
                    gstNumber: vm.form.licensing.gstNumber,
                    panNumber: vm.form.licensing.panNumber,
                    licenses: (vm.form.licensing.licenses || []).map(function (l) {
                        return {
                            id: l.id || 0,
                            licenseType: l.licenseType,
                            licenseNumber: l.licenseNumber,
                            startDate: l.startDate ? new Date(l.startDate).toISOString() : null,
                            expiryDate: l.expiryDate ? new Date(l.expiryDate).toISOString() : null,
                            licenseDocument: l.licenseDocument && (l.licenseDocument.fileUrl || l.licenseDocument.fileName) ? l.licenseDocument : null,
                            additionalDocuments: l.additionalDocuments || []
                        };
                    })
                },
                operational: {
                    yearsInBusiness: vm.form.operational.yearsInBusiness != null && vm.form.operational.yearsInBusiness !== '' ? parseInt(vm.form.operational.yearsInBusiness, 10) : null,
                    deliveryServiceAvailable: !!vm.form.operational.deliveryServiceAvailable,
                    avgMonthlySalesVolume: vm.form.operational.avgMonthlySalesVolume,
                    serviceAreas: splitCsv(vm.form.operational.serviceAreasText),
                    companyTieups: splitCsv(vm.form.operational.companyTieupsText)
                },
                financial: {
                    upiAvailable: !!vm.form.financial.upiAvailable,
                    creditFacility: !!vm.form.financial.creditFacility,
                    sellingViaZiraat: !!vm.form.financial.sellingViaZiraat,
                    bankDetails: vm.form.financial.bankDetails || []
                },
                support: {
                    advisorySupport: !!vm.form.support.advisorySupport,
                    fieldStaffAvailable: !!vm.form.support.fieldStaffAvailable,
                    fieldStaffCount: vm.form.support.fieldStaffCount != null && vm.form.support.fieldStaffCount !== '' ? parseInt(vm.form.support.fieldStaffCount, 10) : null,
                    deliveryRange: vm.form.support.deliveryRange != null && vm.form.support.deliveryRange !== '' ? parseInt(vm.form.support.deliveryRange, 10) : null,
                    computerAvailable: !!vm.form.support.computerAvailable,
                    afterSalesService: vm.form.support.afterSalesService
                }
            };

            userService.updateUserDetails(vm.userId, payload)
                .then(function () {
                    toastr.success('User details updated successfully.');
                    $state.go('user-view', { id: vm.userId });
                })
                .catch(function (response) {
                    var msg = (response && response.data && response.data.error) || 'Failed to update user details.';
                    toastr.error(msg);
                })
                .finally(function () {
                    vm.isSaving = false;
                });
        };

        function init() {
            vm.isLoading = true;
            $q.all([
                userService.getUserDetails(vm.userId),
                userService.getRoles(),
                userService.getVendors(),
                userService.getCustomerGroups()
            ]).then(function (results) {
                var d = results[0].data || {};
                vm.roles = results[1].data || [];
                vm.vendors = results[2].data || [];
                vm.customerGroups = results[3].data || [];

                if (d.user) {
                    vm.form.user = {
                        fullName: d.user.fullName || '',
                        email: d.user.email || '',
                        phoneNumber: d.user.phoneNumber || '',
                        vendorId: d.user.vendorId || null,
                        roleIds: d.user.roleIds || [],
                        customerGroupIds: d.user.customerGroupIds || []
                    };
                }
                if (d.profile) {
                    vm.form.profile = {
                        fullName: d.profile.fullName || '',
                        email: d.profile.email || '',
                        phone: d.profile.phone || '',
                        age: d.profile.age || null,
                        gender: d.profile.gender || '',
                        profilePic: d.profile.profilePic || ''
                    };
                }
                if (d.vendor) {
                    vm.form.vendor = {
                        name: d.vendor.name || '',
                        email: d.vendor.email || '',
                        status: d.vendor.status || 'Inactive',
                        rejectionReason: d.vendor.rejectionReason || ''
                    };
                }
                if (d.business) {
                    vm.form.business = angular.copy(d.business);
                }
                if (d.licensing) {
                    vm.form.licensing = {
                        gstNumber: d.licensing.gstNumber || '',
                        panNumber: d.licensing.panNumber || '',
                        licenses: (d.licensing.licenses || []).map(function (l) {
                            return {
                                id: l.id,
                                licenseType: l.licenseType || '',
                                licenseNumber: l.licenseNumber || '',
                                startDate: parseDate(l.startDate),
                                expiryDate: parseDate(l.expiryDate),
                                licenseDocument: l.licenseDocument ? angular.copy(l.licenseDocument) : { fileName: '', fileUrl: '' },
                                additionalDocuments: angular.copy(l.additionalDocuments || [])
                            };
                        })
                    };
                }
                if (d.operational) {
                    vm.form.operational = {
                        yearsInBusiness: d.operational.yearsInBusiness,
                        deliveryServiceAvailable: !!d.operational.deliveryServiceAvailable,
                        avgMonthlySalesVolume: d.operational.avgMonthlySalesVolume || '',
                        serviceAreasText: (d.operational.serviceAreas || []).join(', '),
                        companyTieupsText: (d.operational.companyTieups || []).join(', ')
                    };
                }
                if (d.financial) {
                    vm.form.financial = {
                        upiAvailable: !!d.financial.upiAvailable,
                        creditFacility: !!d.financial.creditFacility,
                        sellingViaZiraat: !!d.financial.sellingViaZiraat,
                        bankDetails: angular.copy(d.financial.bankDetails || [])
                    };
                }
                if (d.support) {
                    vm.form.support = angular.copy(d.support);
                }
            }).catch(function () {
                toastr.error('Failed to load user details.');
            }).finally(function () {
                vm.isLoading = false;
            });
        }

        init();
    }
})();
